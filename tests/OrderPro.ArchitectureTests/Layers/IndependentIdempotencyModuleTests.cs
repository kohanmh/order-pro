using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.ArchitectureTests.Layers;

// This fixture is deliberately independent of every production module's DTO, domain, errors and policy.
// The executable examples use the actual shared registration, SQL store and transaction owner.
public sealed class IndependentIdempotencyModuleTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly Guid Actor = Guid.Parse("72000000-0000-0000-0000-000000000001");
    private static readonly Guid Resource = Guid.Parse("72000000-0000-0000-0000-000000000002");
    private static readonly Guid RefResource = Guid.Parse("72000000-0000-0000-0000-000000000004");
    private static readonly Guid PreflightResource = Guid.Parse("72000000-0000-0000-0000-000000000005");
    private static readonly Guid OtherActor = Guid.Parse("72000000-0000-0000-0000-000000000003");

    [Fact]
    public async Task Two_independent_modules_reuse_production_SQL_executor_for_all_response_shapes()
    {
        string? database = Environment.GetEnvironmentVariable("ORDERPRO_PERSISTENCE_TEST_SQL");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(database), "Requires disposable SQL Server connection.");
        var alpha = new SqlConnectionStringBuilder(database) { InitialCatalog = $"OrderProIdem08Alpha_{Guid.NewGuid():N}", Pooling = false };
        var beta = new SqlConnectionStringBuilder(database) { InitialCatalog = $"OrderProIdem08Beta_{Guid.NewGuid():N}", Pooling = false };
        IServiceCollection services = new ServiceCollection();
        AddModule<Alpha>(services, alpha.ConnectionString);
        AddModule<Beta>(services, beta.ConnectionString);
        Assert.Throws<InvalidOperationException>(() =>
            services.AddModuleBusinessIdempotency<Alpha, ProbeDb<Alpha>, ProbePolicy<Alpha>>());
        AssertRegistrations<Alpha>(services);
        AssertRegistrations<Beta>(services);
        await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        await using AsyncServiceScope owner = provider.CreateAsyncScope();
        ProbeDb<Alpha> firstDb = owner.ServiceProvider.GetRequiredService<ProbeDb<Alpha>>();
        ProbeDb<Beta> secondDb = owner.ServiceProvider.GetRequiredService<ProbeDb<Beta>>();
        try
        {
            await firstDb.Database.EnsureCreatedAsync(Ct);
            await secondDb.Database.EnsureCreatedAsync(Ct);
            await VerifyScopedRegistrationAsync(provider);
            await VerifyResponsesAsync<Alpha>(provider);
            await VerifyResponsesAsync<Beta>(provider);
            await VerifyHistoryAndPreflightAsync<Alpha>(provider);
            await VerifyHistoryAndPreflightAsync<Beta>(provider);
            await VerifyCorruptDictionaryAsync<Alpha>(provider);
            await VerifyCorruptDictionaryAsync<Beta>(provider);
            Assert.Equal(14, await firstDb.Set<ProbeEffect>().CountAsync(Ct));
            Assert.Equal(14, await secondDb.Set<ProbeEffect>().CountAsync(Ct));
            Assert.Equal(16, await firstDb.Set<IdempotencyRecord>().CountAsync(Ct));
            Assert.Equal(16, await secondDb.Set<IdempotencyRecord>().CountAsync(Ct));
            Assert.All(await firstDb.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(Ct), row => Assert.NotNull(row.CompletedAtUtc));
            Assert.All(await secondDb.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(Ct), row => Assert.NotNull(row.CompletedAtUtc));
        }
        finally
        {
            try
            {
                await firstDb.Database.EnsureDeletedAsync(CancellationToken.None);
            }
            finally
            {
                await secondDb.Database.EnsureDeletedAsync(CancellationToken.None);
            }
        }
    }

    private static void AddModule<TMarker>(IServiceCollection services, string connection)
    {
        services.AddDbContext<ProbeDb<TMarker>>(options => options.UseSqlServer(connection));
        services.AddModuleCommandPersistence<ProbeDb<TMarker>, IProbeUow<TMarker>, ProbeUow<TMarker>>();
        services.AddModuleBusinessIdempotency<TMarker, ProbeDb<TMarker>, ProbePolicy<TMarker>>();
    }

    private static void AssertRegistrations<TMarker>(IServiceCollection services)
    {
        foreach (Type contract in new[] { typeof(IBusinessIdempotency<TMarker>), typeof(IBusinessIdempotencyStore<TMarker>),
            typeof(IIdempotencyPolicy<TMarker>), typeof(ModuleIdempotencyStore<ProbeDb<TMarker>>) })
        {
            ServiceDescriptor descriptor = Assert.Single(services, item => item.ServiceType == contract);
            Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
            Assert.False(descriptor.IsKeyedService);
        }
    }

    private static async Task VerifyScopedRegistrationAsync(ServiceProvider provider)
    {
        await using AsyncServiceScope first = provider.CreateAsyncScope();
        await using AsyncServiceScope second = provider.CreateAsyncScope();
        Assert.IsType<GenericBusinessIdempotency<Alpha>>(first.ServiceProvider.GetRequiredService<IBusinessIdempotency<Alpha>>());
        Assert.IsType<GenericBusinessIdempotency<Beta>>(first.ServiceProvider.GetRequiredService<IBusinessIdempotency<Beta>>());
        Assert.IsType<ProbePolicy<Alpha>>(first.ServiceProvider.GetRequiredService<IIdempotencyPolicy<Alpha>>());
        Assert.IsType<ProbePolicy<Beta>>(first.ServiceProvider.GetRequiredService<IIdempotencyPolicy<Beta>>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<IBusinessIdempotency<Alpha>>(),
            second.ServiceProvider.GetRequiredService<IBusinessIdempotency<Alpha>>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<IBusinessIdempotencyStore<Beta>>(),
            second.ServiceProvider.GetRequiredService<IBusinessIdempotencyStore<Beta>>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<ProbeDb<Alpha>>(),
            second.ServiceProvider.GetRequiredService<ProbeDb<Alpha>>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<ProbeDb<Beta>>(),
            second.ServiceProvider.GetRequiredService<ProbeDb<Beta>>());
        Assert.Same(first.ServiceProvider.GetRequiredService<ProbeDb<Alpha>>(), first.ServiceProvider.GetRequiredService<IProbeUow<Alpha>>().OwnedContext);
        Assert.Same(first.ServiceProvider.GetRequiredService<ProbeDb<Beta>>(), first.ServiceProvider.GetRequiredService<IProbeUow<Beta>>().OwnedContext);
    }

    private static async Task VerifyResponsesAsync<T>(ServiceProvider provider)
    {
        // Both modules use identical operation names, keys, actor and resource values.
        await SaveAndReplayAsync<T, Result>(provider, "void", _ => IdempotencyExecution<T>.Receipt(Operation<T>("void"), IdempotencyStorage.NoResponse()),
            Result.Success(), result => Assert.True(result.IsSuccess));
        await SaveAndReplayAsync<T, Result<Guid>>(provider, "guid", _ => IdempotencyExecution<T>.Resource(Operation<T>("guid")),
            Result.Success(Resource), result => Assert.Equal(Resource, result.Value));
        await SaveAndReplayAsync<T, Result<int>>(provider, "int", _ => IdempotencyExecution<T>.Typed(Operation<T>("int"), IdempotencyStorage.ResourceReference(Contract<int>())),
            Result.Success(7), result => Assert.Equal(7, result.Value));
        await SaveAndReplayAsync<T, Result<long>>(provider, "long", _ => IdempotencyExecution<T>.Typed(Operation<T>("long"), IdempotencyStorage.Snapshot(Contract<long>())),
            Result.Success(long.MaxValue), result => Assert.Equal(long.MaxValue, result.Value));
        await SaveAndReplayAsync<T, Result<string>>(provider, "text", _ => IdempotencyExecution<T>.Typed(Operation<T>("text"), IdempotencyStorage.Snapshot(Contract<string>())),
            Result.Success("original"), result => Assert.Equal("original", result.Value));
        await SaveAndReplayAsync<T, Result<ProbeSnapshot>>(provider, "dto", _ => IdempotencyExecution<T>.Typed(Operation<T>("dto"),
            IdempotencyStorage.Snapshot(Contract<ProbeSnapshot>().WithValidation(value => value.Count > 0))),
            Result.Success(new ProbeSnapshot(Resource, 3)), result => Assert.Equal(new ProbeSnapshot(Resource, 3), result.Value));
        int[] values = [1, 2, 3];
        await SaveAndReplayAsync<T, Result<int[]>>(provider, "collection", _ => IdempotencyExecution<T>.Typed(Operation<T>("collection"), IdempotencyStorage.Snapshot(Contract<int[]>())),
            Result.Success(values), result => Assert.Equal(values, result.Value));
        string large = new('x', 5000);
        await SaveAndReplayAsync<T, Result<string>>(provider, "compact", _ => IdempotencyExecution<T>.Typed(Operation<T>("compact"),
            IdempotencyStorage.CompactSnapshot(Contract<string>(), Contract<int>(), text => text.Length, count => new string('x', count), (a, b) => a == b)),
            Result.Success(large), result => Assert.Equal(large, result.Value));
        await SaveAndReplayAsync<T, Result<ProbeSnapshot>>(provider, "reference", db => IdempotencyExecution<T>.Typed(Operation<T>("reference"),
            IdempotencyStorage.BusinessReference(Contract<ProbeSnapshot>(), snapshot => snapshot.Id,
                async (id, ct) => Result.Success(new ProbeSnapshot(id, (await db.Set<ProbeEffect>().AsNoTracking().SingleAsync(row => row.Id == id && row.Key == "reference", ct)).Amount)))),
            Result.Success(new ProbeSnapshot(RefResource, 9)), result => Assert.Equal(new ProbeSnapshot(RefResource, 9), result.Value), amount: 9);
        await SaveAndReplayAsync<T, Result>(provider, "multi", _ => IdempotencyExecution<T>.Receipt(Operation<T>("multi"), IdempotencyStorage.NoResponse()),
            Result.Success(), result => Assert.True(result.IsSuccess), additional: true);
    }

    private static async Task SaveAndReplayAsync<T, TResult>(ServiceProvider provider, string key,
        Func<ProbeDb<T>, IdempotencyExecution<T, TResult>> definition, TResult response, Action<TResult> check,
        int amount = 0, bool additional = false) where TResult : Result
    {
        long firstTrips = -1, replayTrips = -1;
        TResult saved = await ExecuteAsync(provider, definition, async (db, scope, ct) =>
        {
            if (additional)
            {
                Assert.True((await scope.ReserveAdditionalAsync(Operation<T>("multi-secondary-a"), IdempotencySecondaryCompletion.ForResource(Resource), ct)).IsSuccess);
                Assert.True((await scope.ReserveAdditionalAsync(Operation<T>("multi-secondary-b"), IdempotencySecondaryCompletion.WithoutResponse(), ct)).IsSuccess);
            }
            Guid rowId = key == "reference" ? RefResource : Guid.NewGuid();
            if (response is Result<Guid> identifier)
            {
                rowId = identifier.Value;
            }
            db.Add(new ProbeEffect { Id = rowId, Key = key, Amount = amount });
            return response;
        }, trips => firstTrips = trips);
        check(saved);
        TResult replay = await ExecuteAsync(provider, definition, (_, _, _) => throw new InvalidOperationException("Replay must not stage."), trips => replayTrips = trips);
        check(replay);
        Assert.True(firstTrips > 0 && replayTrips > 0);
        if (typeof(T) == typeof(Alpha))
        {
            TestContext.Current.TestOutputHelper!.WriteLine($"SQL driver round trips ({key}): first={firstTrips}; replay={replayTrips}.");
        }
        await using AsyncServiceScope read = provider.CreateAsyncScope();
        ProbeDb<T> db = read.ServiceProvider.GetRequiredService<ProbeDb<T>>();
        IBusinessIdempotency<T> reader = read.ServiceProvider.GetRequiredService<IBusinessIdempotency<T>>();
        IdempotencyExecution<T, TResult> operation = definition(db);
        IReadOnlyList<IdempotencyInspection<TResult>> batch = await reader.InspectBatchAsync([operation, operation], Ct);
        Assert.Equal(2, batch.Count);
        Assert.All(batch, item =>
        {
            Assert.Equal(IdempotencyInspectionStatus.Replay, item.Status);
            check(item.Result);
        });
        Assert.Single(await db.Set<ProbeEffect>().AsNoTracking().Where(row => row.Key == key).ToListAsync(Ct));
        IdempotencyRecord receipt = await db.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(row => row.IdempotencyKey == key, Ct);
        Assert.Equal($"actor:{Actor:N}", receipt.ScopeKey);
        Assert.NotNull(receipt.CompletedAtUtc);
        if (key == "compact")
        {
            Assert.Equal("5000", receipt.Result);
        }
        if (key == "void")
        {
            Assert.Equal(2, receipt.ResultVersion);
            Assert.Null(receipt.ResourceId);
        }
        if (additional)
        {
            Assert.Equal(3, await db.Set<IdempotencyRecord>().CountAsync(row => row.IdempotencyKey.StartsWith("multi"), Ct));
        }
    }

    private static async Task VerifyHistoryAndPreflightAsync<T>(ServiceProvider provider)
    {
        const string history = "history";
        await SaveAndReplayAsync<T, Result<int>>(provider, history,
            _ => IdempotencyExecution<T>.Typed(Operation<T>(history), IdempotencyStorage.Snapshot(Contract<int>())),
            Result.Success(4), result => Assert.Equal(4, result.Value));
        Result<ProbeSnapshot> old = await ExecuteAsync<T, Result<ProbeSnapshot>>(provider,
            _ => IdempotencyExecution<T>.Typed(Operation<T>(history), IdempotencyStorage.Snapshot(
                Contract<ProbeSnapshot>(4).WithHistorical(3, Info<int>(), value => new ProbeSnapshot(Resource, value)))),
            (_, _, _) => throw new InvalidOperationException("Historical replay must not stage."));
        Assert.Equal(new ProbeSnapshot(Resource, 4), old.Value);
        Result<int> wrongResource = await ExecuteAsync<T, Result<int>>(provider,
            _ => IdempotencyExecution<T>.Typed(Operation<T>(history, resource: OtherActor), IdempotencyStorage.Snapshot(Contract<int>())),
            (_, _, _) => throw new InvalidOperationException("Conflict must not stage."));
        Assert.Equal(new ProbePolicy<T>().Conflict("probe.operation"), wrongResource.Error);

        // A real committed receipt arrives between initial inspection and an eligible preparation failure.
        await using AsyncServiceScope loser = provider.CreateAsyncScope();
        IBusinessIdempotency<T> executor = loser.ServiceProvider.GetRequiredService<IBusinessIdempotency<T>>();
        Result<Guid> replay = await executor.ExecuteAsync(IdempotencyExecution<T>.Resource(Operation<T>("preflight")),
            IdempotencyPreflightPlan<T, Result<Guid>>.Primary,
            async (_, _) =>
            {
                await SaveAndReplayAsync<T, Result<Guid>>(provider, "preflight", _ => IdempotencyExecution<T>.Resource(Operation<T>("preflight")),
                    Result.Success(PreflightResource), result => Assert.Equal(PreflightResource, result.Value));
                return IdempotencyPreparation<int>.RejectAndRecheck(Error.Problem("probe.dependency", "Fixture unavailable"), IdempotencyRecheckMode.CommittedPrimary);
            },
            (int _, IdempotencyReservedMutation<T, Result<Guid>> _, CancellationToken _) => throw new InvalidOperationException("Recheck must not mutate."), Ct);
        Assert.Equal(PreflightResource, replay.Value);
        IdempotencyInspection<Result<int>> otherActor = await executor.InspectAsync(
            IdempotencyExecution<T>.Typed(Operation<T>(history, actor: OtherActor), IdempotencyStorage.Snapshot(Contract<int>())), Ct);
        Assert.Equal(IdempotencyInspectionStatus.Available, otherActor.Status);
        Assert.False(otherActor.HasResult);

        // A successful preflight supplies prepared data to the existing transaction owner.
        await using AsyncServiceScope preparedScope = provider.CreateAsyncScope();
        IServiceProvider preparedServices = preparedScope.ServiceProvider;
        ProbeDb<T> preparedDb = preparedServices.GetRequiredService<ProbeDb<T>>();
        IdempotencyExecution<T, Result<int>> definition = IdempotencyExecution<T>.Typed(Operation<T>("prepared"), IdempotencyStorage.Snapshot(Contract<int>()));
        Result<int> prepared = await preparedServices.GetRequiredService<IBusinessIdempotency<T>>().ExecuteAsync(definition,
            IdempotencyPreflightPlan<T, Result<int>>.Primary,
            (_, _) =>
            {
                Assert.Null(preparedDb.Database.CurrentTransaction);
                return Task.FromResult(IdempotencyPreparation<int>.Ready(11));
            },
            async (amount, reserve, ct) =>
            {
                Result result = await preparedServices.GetRequiredService<ITransactionExecutor<IProbeUow<T>>>().ExecuteAsync(
                    preparedServices.GetRequiredService<IProbeUow<T>>(), async inner =>
                        await reserve((_, _) =>
                        {
                            Assert.NotNull(preparedDb.Database.CurrentTransaction);
                            preparedDb.Add(new ProbeEffect { Id = Guid.NewGuid(), Key = "prepared", Amount = amount });
                            return Task.FromResult(Result.Success(amount));
                        }, inner), TransactionIsolation.Serializable, ct);
                return (Result<int>)result;
            }, Ct);
        Assert.Equal(11, prepared.Value);
        Assert.Equal(11, (await ExecuteAsync<T, Result<int>>(provider, _ => definition,
            (_, _, _) => throw new InvalidOperationException("Prepared replay must not stage."))).Value);
        Assert.False(executor.ValidateKey("").IsSuccess);
        Assert.Equal(new ProbePolicy<T>().KeyRequired, executor.ValidateKey("").Error);
    }

    private static async Task VerifyCorruptDictionaryAsync<T>(ServiceProvider provider)
    {
        const string key = "dictionary";
        var value = new Dictionary<string, int> { ["count"] = 1 };
        static IdempotencyExecution<T, Result<Dictionary<string, int>>> Definition() =>
            IdempotencyExecution<T>.Typed(Operation<T>(key), IdempotencyStorage.Snapshot(Contract<Dictionary<string, int>>()));
        await SaveAndReplayAsync<T, Result<Dictionary<string, int>>>(provider, key, _ => Definition(),
            Result.Success(value), result => Assert.Equal(1, result.Value["count"]));
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        ProbeDb<T> db = scope.ServiceProvider.GetRequiredService<ProbeDb<T>>();
        IdempotencyRecord before = await db.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(row => row.IdempotencyKey == key, Ct);
        const string ambiguous = "{\"count\":1,\"count\":2}";
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE probe.IdempotencyRecords SET Result={ambiguous} WHERE Id={before.Id}", Ct);
        Result<Dictionary<string, int>> rejected = await ExecuteAsync<T, Result<Dictionary<string,int>>>(provider,
            _ => Definition(), (_, _, _) => throw new InvalidOperationException("Corrupt snapshot must not reexecute."));
        Assert.Equal(new ProbePolicy<T>().Conflict("probe.operation"), rejected.Error);
        IdempotencyRecord after = await db.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(row => row.Id == before.Id, Ct);
        Assert.Equal((ambiguous, before.CompletedAtUtc), (after.Result, after.CompletedAtUtc));
        Assert.Single(await db.Set<ProbeEffect>().AsNoTracking().Where(row => row.Key == key).ToListAsync(Ct));
    }

    private static async Task<TResult> ExecuteAsync<T, TResult>(ServiceProvider provider,
        Func<ProbeDb<T>, IdempotencyExecution<T, TResult>> definition,
        Func<ProbeDb<T>, IIdempotencyReservationScope<T>, CancellationToken, Task<TResult>> stage, Action<long>? measure = null) where TResult : Result
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        ProbeDb<T> db = services.GetRequiredService<ProbeDb<T>>();
        IBusinessIdempotency<T> executor = services.GetRequiredService<IBusinessIdempotency<T>>();
        var connection = (SqlConnection)db.Database.GetDbConnection();
        if (measure is not null)
        {
            connection.StatisticsEnabled = true;
            connection.ResetStatistics();
        }
        Result result = await services.GetRequiredService<ITransactionExecutor<IProbeUow<T>>>().ExecuteAsync(
            services.GetRequiredService<IProbeUow<T>>(), async token => await executor.ExecuteAsync(definition(db),
                (reservations, inner) => stage(db, reservations, inner), token), TransactionIsolation.Serializable, Ct);
        if (measure is not null && connection.RetrieveStatistics()["ServerRoundtrips"] is long trips)
        {
            measure(trips);
            connection.StatisticsEnabled = false;
        }
        return (TResult)result;
    }

    private static IdempotencyOperation<T> Operation<T>(string key, Guid? actor = null, Guid? resource = null) =>
        new("probe.operation", key, BusinessIdempotencyFingerprint.ComputeVersion2(actor ?? Actor, resource ?? Resource),
            Context: new IdempotencyOperationContext(ActorKey: (actor ?? Actor).ToString("N"), ResourceKey: (resource ?? Resource).ToString("N")));

    private static JsonTypeInfo<T> Info<T>() => (JsonTypeInfo<T>)JsonSerializerOptions.Default.GetTypeInfo(typeof(T));
    private static IdempotencyResponse<T> Contract<T>(int version = 3) => new(version, Info<T>());
    internal sealed record ProbeSnapshot(Guid Id, int Count);
    private sealed class Alpha;
    private sealed class Beta;
    private sealed class ProbePolicy<T> : IIdempotencyPolicy<T>
    {
        public Error KeyRequired => Error.Problem($"probe.{typeof(T).Name}.key", "Key required.");
        public Error Conflict(string operationName) => Error.Problem($"probe.{typeof(T).Name}.conflict", "Conflicting operation.");
        public IdempotencyIdentity CreateIdentity(string operationName, string key) => new(operationName, "module", key);
        public IdempotencyIdentity CreateIdentity(IdempotencyOperation<T> operation) =>
            new(operation.Name, $"actor:{operation.Context?.ActorKey ?? throw new InvalidOperationException("Actor required.")}", operation.Key);
    }
    private interface IProbeUow<T> : ICommandUnitOfWork { ProbeDb<T> OwnedContext { get; } }
    private sealed class ProbeUow<T> : EfUnitOfWork<ProbeDb<T>>, IProbeUow<T>
    {
        public ProbeUow(ProbeDb<T> db) : base(db) => OwnedContext = db;
        public ProbeDb<T> OwnedContext { get; }
    }
    private sealed class ProbeDb<T>(DbContextOptions<ProbeDb<T>> options) : ModuleDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.HasDefaultSchema("probe");
            modelBuilder.ConfigureModuleMessaging("probe");
            modelBuilder.Entity<ProbeEffect>(entity => { entity.ToTable("Effects"); entity.HasKey(row => row.Id); });
        }
    }

    private sealed class ProbeEffect
    {
        public Guid Id { get; set; }
        public string Key { get; set; } = "";
        public int Amount { get; set; }
    }
}
