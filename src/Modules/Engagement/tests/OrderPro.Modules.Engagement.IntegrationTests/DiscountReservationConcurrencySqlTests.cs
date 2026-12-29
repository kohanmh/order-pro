#pragma warning disable IDE0007
#pragma warning disable IDE0008
#pragma warning disable CA2100
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.TransitionDiscountReservation;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Infrastructure;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.IntegrationTests;

/// <summary>
/// SQL Server reservation checks on a throwaway database. Each concurrent
/// request uses its own scope and DbContext.
/// </summary>
public sealed class DiscountReservationConcurrencySqlTests
{
    [Fact]
    public async Task Independent_orders_reserve_concurrently_without_a_global_lock()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        const int count = 20;
        var products = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();
        for (int i = 0; i < count; i++)
        {
            await host.InsertProductDiscountAsync($"IND-{i:00}", products[i], usageLimit: 0);
        }

        await host.InsertUnrelatedRunningDiscountsAsync(200);

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Result<DiscountReservationResponse>>[] tasks =
        [
            .. Enumerable.Range(0, count).Select(async i =>
            {
                await start.Task;
                return await host.ReserveAsync(Guid.NewGuid(), products[i], $"ind-{i}");
            })
        ];
        var watch = Stopwatch.StartNew();
        start.SetResult();
        Result<DiscountReservationResponse>[] results = await Task.WhenAll(tasks);
        watch.Stop();

        Assert.All(results, result => Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : ""));
        Assert.Equal(count, results.Select(result => result.Value.ReservationId).Distinct().Count());
        Assert.True(watch.ElapsedMilliseconds < 15_000, $"Independent reservations took {watch.ElapsedMilliseconds} ms.");

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM [engagement].[DiscountReservations];";
        Assert.Equal(count, (int)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken) ?? 0));
    }

    [Fact]
    public async Task Shared_usage_limit_never_exceeds_capacity()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid discountId = await host.InsertProductDiscountAsync("CAP-10", productId, usageLimit: 10);

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Result<DiscountReservationResponse>>[] tasks =
        [
            .. Enumerable.Range(0, 20).Select(async i =>
            {
                await start.Task;
                return await host.ReserveAsync(Guid.NewGuid(), productId, $"cap-{i}");
            })
        ];
        start.SetResult();
        Result<DiscountReservationResponse>[] results = await Task.WhenAll(tasks);

        int succeeded = results.Count(result => result.IsSuccess);
        int rejected = results.Count(result =>
            result.IsFailure && result.Error.Code is "Discounts.CapacityExhausted" or "DiscountReservations.SchemeChanged");
        Assert.Equal(10, succeeded);
        Assert.Equal(10, rejected);

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText =
            """
            SELECT ReservedUsageCount, UsageCount, UsageLimit
            FROM [engagement].[Discounts]
            WHERE Id = @Id;
            """;
        command.Parameters.AddWithValue("@Id", discountId);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        Assert.True(await reader.ReadAsync(TestContext.Current.CancellationToken));
        Assert.Equal(10, reader.GetInt32(0));
        Assert.Equal(0, reader.GetInt32(1));
        Assert.Equal(10, reader.GetInt32(2));
    }

    [Fact]
    public async Task Duplicate_idempotency_key_creates_one_reservation()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        await host.InsertProductDiscountAsync("DUP-1", productId, usageLimit: 5);
        Guid orderId = Guid.NewGuid();
        Guid customerId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        Guid paymentMethodId = Guid.NewGuid();

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Result<DiscountReservationResponse>>[] tasks =
        [
            .. Enumerable.Range(0, 20).Select(async _ =>
            {
                await start.Task;
                return await host.ReserveAsync(orderId, productId, "same-key", customerId, itemId, paymentMethodId);
            })
        ];
        start.SetResult();
        Result<DiscountReservationResponse>[] results = await Task.WhenAll(tasks);

        Assert.All(results, result => Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : ""));
        Assert.Single(results.Select(result => result.Value.ReservationId).Distinct());

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText = "SELECT ReservedUsageCount FROM [engagement].[Discounts];";
        Assert.Equal(1, (int)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken) ?? 0));
    }

    [Fact]
    public async Task Scoped_candidate_load_does_not_read_unrelated_running_schemes()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid matchId = await host.InsertProductDiscountAsync("MATCH", productId, usageLimit: 0);
        await host.InsertUnrelatedRunningDiscountsAsync(1000);

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        var watch = Stopwatch.StartNew();
        IReadOnlyList<DiscountCandidate> candidates = await DiscountSchemeLoader.LoadRunningAsync(
            sql,
            DateTime.UtcNow,
            excludeRequiresCode: false,
            scope: new DiscountSchemeScope(
                [productId],
                [],
                Guid.NewGuid(),
                [],
                [],
                [],
                FilterAudienceCategories: true),
            cancellationToken: TestContext.Current.CancellationToken);
        watch.Stop();

        Assert.Contains(candidates, candidate => candidate.Scheme.Id == matchId);
        Assert.True(candidates.Count < 50, $"Scoped load returned {candidates.Count} candidates.");
        Assert.True(watch.ElapsedMilliseconds < 5_000, $"Scoped candidate load took {watch.ElapsedMilliseconds} ms.");
    }

    [Fact]
    public async Task Empty_discount_reservation_does_not_touch_unrelated_schemes()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        await host.InsertUnrelatedRunningDiscountsAsync(50);
        Guid productId = Guid.NewGuid();
        Result<DiscountReservationResponse> reserved =
            await host.ReserveAsync(Guid.NewGuid(), productId, "empty-1");
        Assert.True(reserved.IsSuccess, reserved.IsFailure ? reserved.Error.Code : "");
        Assert.Empty(reserved.Value.Quote.Applied ?? []);

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText =
            """
            SELECT
                (SELECT COUNT(*) FROM [engagement].[DiscountReservations]),
                (SELECT COUNT(*) FROM [engagement].[DiscountReservationEntries]),
                (SELECT ISNULL(SUM(ReservedUsageCount), 0) FROM [engagement].[Discounts]);
            """;
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        Assert.True(await reader.ReadAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, reader.GetInt32(0));
        Assert.Equal(0, reader.GetInt32(1));
        Assert.Equal(0, reader.GetInt32(2));
    }

    [Fact]
    public async Task Shared_discounts_lock_in_stable_order_without_deadlock()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid first = await host.InsertProductDiscountAsync("LOCK-A", productId, usageLimit: 0);
        Guid second = await host.InsertProductDiscountAsync("LOCK-B", productId, usageLimit: 0);

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Result<DiscountReservationResponse>>[] tasks =
        [
            .. Enumerable.Range(0, 8).Select(async i =>
            {
                await start.Task;
                return await host.ReserveAsync(Guid.NewGuid(), productId, $"lock-{i}");
            })
        ];
        start.SetResult();
        Result<DiscountReservationResponse>[] results = await Task.WhenAll(tasks);
        Assert.All(results, result => Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : ""));

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText =
            """
            SELECT Id, ReservedUsageCount
            FROM [engagement].[Discounts]
            WHERE Id IN (@First, @Second);
            """;
        command.Parameters.AddWithValue("@First", first);
        command.Parameters.AddWithValue("@Second", second);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var reserved = new Dictionary<Guid, int>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            reserved[reader.GetGuid(0)] = reader.GetInt32(1);
        }

        Assert.Equal(8, reserved[first]);
        Assert.Equal(8, reserved[second]);
    }

    [Fact]
    public async Task Concurrent_commit_and_release_leave_one_terminal_state()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid discountId = await host.InsertProductDiscountAsync("TERM-1", productId, usageLimit: 5);
        Result<DiscountReservationResponse> reserved =
            await host.ReserveAsync(Guid.NewGuid(), productId, "term-reserve");
        Assert.True(reserved.IsSuccess, reserved.IsFailure ? reserved.Error.Code : "");

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Result<DiscountReservationResponse>> commit = Task.Run(async () =>
        {
            await start.Task;
            return await host.TransitionAsync(reserved.Value.ReservationId, commit: true, "term-commit");
        });
        Task<Result<DiscountReservationResponse>> release = Task.Run(async () =>
        {
            await start.Task;
            return await host.TransitionAsync(reserved.Value.ReservationId, commit: false, "term-release");
        });
        start.SetResult();
        Result<DiscountReservationResponse>[] results = await Task.WhenAll(commit, release);
        string codes = string.Join(",", results.Select(result => result.IsSuccess ? "ok" : result.Error.Code));
        Assert.True(results.Count(result => result.IsSuccess) == 1, codes);
        Assert.True(
            results.Count(result => result.IsFailure && result.Error.Code == "DiscountReservations.Terminal") == 1,
            codes);

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText =
            """
            SELECT r.State, d.ReservedUsageCount, d.UsageCount
            FROM [engagement].[DiscountReservations] AS r
            CROSS JOIN [engagement].[Discounts] AS d
            WHERE r.Id = @ReservationId AND d.Id = @DiscountId;
            """;
        command.Parameters.AddWithValue("@ReservationId", reserved.Value.ReservationId);
        command.Parameters.AddWithValue("@DiscountId", discountId);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        Assert.True(await reader.ReadAsync(TestContext.Current.CancellationToken));
        string state = reader.GetString(0);
        Assert.Equal(0, reader.GetInt32(1));
        if (state == "Committed")
        {
            Assert.Equal(1, reader.GetInt32(2));
        }
        else
        {
            Assert.Equal("Released", state);
            Assert.Equal(0, reader.GetInt32(2));
        }
    }

    [Fact]
    public async Task Repeated_release_does_not_restore_quota_twice()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid discountId = await host.InsertProductDiscountAsync("REL-1", productId, usageLimit: 5);
        Result<DiscountReservationResponse> reserved =
            await host.ReserveAsync(Guid.NewGuid(), productId, "rel-reserve");
        Assert.True(reserved.IsSuccess, reserved.IsFailure ? reserved.Error.Code : "");

        Result<DiscountReservationResponse> first =
            await host.TransitionAsync(reserved.Value.ReservationId, commit: false, "rel-1");
        Result<DiscountReservationResponse> second =
            await host.TransitionAsync(reserved.Value.ReservationId, commit: false, "rel-1");
        Assert.True(first.IsSuccess, first.IsFailure ? first.Error.Code : "");
        Assert.True(second.IsSuccess, second.IsFailure ? second.Error.Code : "");

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText =
            "SELECT ReservedUsageCount, UsageCount FROM [engagement].[Discounts] WHERE Id = @Id;";
        command.Parameters.AddWithValue("@Id", discountId);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        Assert.True(await reader.ReadAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, reader.GetInt32(0));
        Assert.Equal(0, reader.GetInt32(1));
    }

    [Fact]
    public async Task Candidate_and_reserve_timings_are_recorded_for_growing_catalogs()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid matchId = await host.InsertProductDiscountAsync("PERF", productId, usageLimit: 0);
        int[] sizes = [100, 1000, 9000];
        int inserted = 0;
        foreach (int size in sizes)
        {
            await host.InsertUnrelatedRunningDiscountsAsync(size - inserted);
            inserted = size;
            await host.MeasureCandidateLoadAsync(productId, matchId, size);
        }

        var samples = new List<long>();
        for (int i = 0; i < 8; i++)
        {
            var watch = Stopwatch.StartNew();
            Result<DiscountReservationResponse> reserved =
                await host.ReserveAsync(Guid.NewGuid(), productId, $"perf-{i}");
            watch.Stop();
            Assert.True(reserved.IsSuccess, reserved.IsFailure ? reserved.Error.Code : "");
            samples.Add(watch.ElapsedMilliseconds);
        }

        samples.Sort();
        Console.WriteLine(
            $"RESERVE_AFTER n={samples.Count} min={samples[0]} median={samples[samples.Count / 2]} max={samples[^1]}");
    }

    private sealed class ReservationSqlHost : IAsyncDisposable
    {
        private readonly ServiceProvider provider;
        private readonly string database;
        private readonly string server;

        private ReservationSqlHost(ServiceProvider provider, string connectionString, string database, string server)
        {
            this.provider = provider;
            ConnectionString = connectionString;
            this.database = database;
            this.server = server;
        }

        public string ConnectionString { get; }

        public static async Task<ReservationSqlHost> CreateAsync()
        {
            string? server = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
            if (string.IsNullOrWhiteSpace(server))
            {
                Assert.Skip("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER is not set.");
            }

            string database = $"OrderPro_Engagement_Reserve_{Guid.NewGuid():N}";
            var builder = new SqlConnectionStringBuilder(server) { InitialCatalog = database };
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:WriteDatabase"] = builder.ConnectionString,
                    ["Engagement:Catalog:BaseUrl"] = "http://127.0.0.1/",
                    ["Engagement:Pricing:BaseUrl"] = "http://127.0.0.1/",
                    ["Engagement:Customers:BaseUrl"] = "http://127.0.0.1/"
                }).Build();
            ServiceProvider provider = new ServiceCollection()
                .AddLogging()
                .AddEngagementModule(configuration)
                .BuildServiceProvider();
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            EngagementDbContext db = scope.ServiceProvider.GetRequiredService<EngagementDbContext>();
            await db.Database.MigrateAsync(TestContext.Current.CancellationToken);
            return new ReservationSqlHost(provider, builder.ConnectionString, database, server);
        }

        public async Task<Guid> InsertProductDiscountAsync(string code, Guid productId, int usageLimit)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IDiscountRepository discounts = scope.ServiceProvider.GetRequiredService<IDiscountRepository>();
            EngagementDbContext db = scope.ServiceProvider.GetRequiredService<EngagementDbContext>();
            Result<Discount> created = Discount.Create(
                code,
                code,
                DiscountCategory.Product,
                PromotionValueKind.Percent,
                10,
                0,
                0,
                0,
                false,
                false,
                1,
                usageLimit,
                null,
                null,
                DateTime.UtcNow);
            Assert.True(created.IsSuccess, created.IsFailure ? created.Error.Code : "");
            Assert.True(created.Value.ReplaceTargets([productId], [], [], [], [], []).IsSuccess);
            discounts.Insert(created.Value);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            return created.Value.Id;
        }

        public async Task MeasureCandidateLoadAsync(Guid productId, Guid matchId, int catalogSize)
        {
            await using var sql = new SqlConnection(ConnectionString);
            await sql.OpenAsync(TestContext.Current.CancellationToken);
            var samples = new List<long>();
            IReadOnlyList<DiscountCandidate> last = [];
            for (int i = 0; i < 6; i++)
            {
                var watch = Stopwatch.StartNew();
                last = await DiscountSchemeLoader.LoadRunningAsync(
                    sql,
                    DateTime.UtcNow,
                    excludeRequiresCode: false,
                    scope: new DiscountSchemeScope(
                        [productId],
                        [],
                        Guid.NewGuid(),
                        [],
                        [],
                        [],
                        FilterAudienceCategories: true),
                    cancellationToken: TestContext.Current.CancellationToken);
                watch.Stop();
                if (i > 0)
                {
                    samples.Add(watch.ElapsedMilliseconds);
                }
            }

            samples.Sort();
            Console.WriteLine(
                $"CANDIDATE_AFTER catalog={catalogSize} candidates={last.Count} min={samples[0]} median={samples[samples.Count / 2]} max={samples[^1]}");
            Assert.Contains(last, candidate => candidate.Scheme.Id == matchId);
            Assert.True(last.Count < 50, $"Catalog {catalogSize} returned {last.Count} candidates.");
        }

        public async Task<Result<DiscountReservationResponse>> TransitionAsync(
            Guid reservationId,
            bool commit,
            string idempotencyKey)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            EngagementDbContext db = scope.ServiceProvider.GetRequiredService<EngagementDbContext>();
            var handler = new TransitionDiscountReservationCommandHandler(
                scope.ServiceProvider.GetRequiredService<IDiscountRepository>(),
                scope.ServiceProvider.GetRequiredService<IDiscountReservationRepository>(),
                scope.ServiceProvider.GetRequiredService<IDiscountUsageRepository>(),
                new TestClock(DateTime.UtcNow),
                db);
            return await handler.Handle(
                new TransitionDiscountReservationCommand(reservationId, idempotencyKey, commit),
                TestContext.Current.CancellationToken);
        }

        public async Task InsertUnrelatedRunningDiscountsAsync(int count)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IDiscountRepository discounts = scope.ServiceProvider.GetRequiredService<IDiscountRepository>();
            EngagementDbContext db = scope.ServiceProvider.GetRequiredService<EngagementDbContext>();
            for (int i = 0; i < count; i++)
            {
                Result<Discount> created = Discount.Create(
                    $"UNREL-{i:0000}",
                    $"UNREL-{i:0000}",
                    DiscountCategory.Product,
                    PromotionValueKind.Percent,
                    5,
                    0,
                    0,
                    0,
                    false,
                    false,
                    1,
                    0,
                    null,
                    null,
                    DateTime.UtcNow);
                Assert.True(created.IsSuccess);
                Assert.True(created.Value.ReplaceTargets([Guid.NewGuid()], [], [], [], [], []).IsSuccess);
                discounts.Insert(created.Value);
            }

            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        public Task<Result<DiscountReservationResponse>> ReserveAsync(
            Guid orderId,
            Guid productId,
            string idempotencyKey) =>
            ReserveAsync(orderId, productId, idempotencyKey, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        public async Task<Result<DiscountReservationResponse>> ReserveAsync(
            Guid orderId,
            Guid productId,
            string idempotencyKey,
            Guid customerId,
            Guid itemId,
            Guid paymentMethodId)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            EngagementDbContext db = scope.ServiceProvider.GetRequiredService<EngagementDbContext>();
            var handler = new ReserveDiscountsCommandHandler(
                scope.ServiceProvider.GetRequiredService<IDiscountRepository>(),
                scope.ServiceProvider.GetRequiredService<IDiscountReservationRepository>(),
                new TestClock(DateTime.UtcNow),
                db,
                new DbConnectionFactory(ConnectionString),
                NullLogger<ReserveDiscountsCommandHandler>.Instance);
            return await handler.Handle(
                new ReserveDiscountsCommand(
                    orderId,
                    idempotencyKey,
                    new QuoteDiscountsInput(
                        customerId,
                        [],
                        [],
                        paymentMethodId,
                        [],
                        [new QuoteDiscountLine(itemId, productId, null, 2, 10_000, 1, [])])),
                TestContext.Current.CancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await provider.DisposeAsync();
            var master = new SqlConnectionStringBuilder(server) { InitialCatalog = "master" };
            await using var connection = new SqlConnection(master.ConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText =
                $"""
                IF DB_ID(@name) IS NOT NULL
                BEGIN
                    ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{database}];
                END
                """;
            command.Parameters.AddWithValue("@name", database);
            await command.ExecuteNonQueryAsync();
        }

        private sealed class TestClock(DateTime now) : IDateTimeProvider
        {
            public DateTime UtcNow => now;
            public DateTime Now => now;
        }
    }
}
