using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class SharedPersistenceSqlTests
{
    [Fact]
    public async Task Repositories_share_tracked_changes_and_explicit_rollback()
    {
        string? database = Environment.GetEnvironmentVariable("ORDERPRO_PERSISTENCE_TEST_SQL");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(database), "Requires a disposable SQL Server test connection.");
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(database);
        await connection.OpenAsync(ct);
        DbContextOptions<TestContextDb> options =
            new DbContextOptionsBuilder<TestContextDb>().UseSqlServer(connection)
                .AddInterceptors(new InsertOutboxMessagesInterceptor()).Options;
        await using ServiceProvider services = new ServiceCollection()
            .AddScoped(_ => new TestContextDb(options))
            .AddModuleCommandPersistence<TestContextDb, ITestRepositoryUnitOfWork, TestUnitOfWork>()
            .AddTransient<TestRepository>()
            .BuildServiceProvider(validateScopes: true);
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        TestContextDb context = scope.ServiceProvider.GetRequiredService<TestContextDb>();
        await CreateTablesAsync(context, ct);

        TestRepository firstRepository = scope.ServiceProvider.GetRequiredService<TestRepository>();
        TestRepository secondRepository = scope.ServiceProvider.GetRequiredService<TestRepository>();
        var unitOfWork = new TestUnitOfWork(context);

        firstRepository.Add(new TestAggregate(1));
        secondRepository.Add(new TestAggregate(2));
        Assert.False(await firstRepository.ExistsAsync(entity => entity.Id == 1, ct));
        await unitOfWork.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        TestAggregate aggregate = Assert.IsType<TestAggregate>(await firstRepository.GetByIdAsync(1, ct));
        Assert.Same(aggregate, await secondRepository.GetByIdAsync(1, ct));
        await using AsyncServiceScope staleScope = services.CreateAsyncScope();
        TestContextDb staleContext = staleScope.ServiceProvider.GetRequiredService<TestContextDb>();
        TestRepository staleRepository = staleScope.ServiceProvider.GetRequiredService<TestRepository>();
        TestAggregate stale = Assert.IsType<TestAggregate>(await staleRepository.GetByIdAsync(1, ct));
        aggregate.ChangeValue(10);
        await unitOfWork.SaveChangesAsync(ct);
        stale.ChangeValue(30);
        var staleUnitOfWork = new TestUnitOfWork(staleContext);
        CommandWriteException conflict = await Assert.ThrowsAsync<CommandWriteException>(
            () => staleUnitOfWork.SaveChangesAsync(ct));
        Assert.IsType<DbUpdateConcurrencyException>(conflict.InnerException);
        Assert.Equal(PersistenceFailure.Concurrency, PersistenceExceptionClassifier.Classify(conflict).Kind);
        Assert.Equal(1, await context.Set<OutboxMessage>().CountAsync(ct));
        context.ChangeTracker.Clear();

        aggregate = Assert.IsType<TestAggregate>(await firstRepository.GetByIdAsync(1, ct));
        Assert.Equal(10, aggregate.Value);
        TestAggregate other = Assert.IsType<TestAggregate>(await secondRepository.GetByIdAsync(2, ct));
        await using (IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(ct))
        {
            aggregate.ChangeValue(20);
            secondRepository.Delete(other);
            await unitOfWork.SaveChangesAsync(ct);
            Assert.False(await secondRepository.ExistsAsync(entity => entity.Id == 2, ct));
            Assert.Equal(2, await context.Set<OutboxMessage>().CountAsync(ct));
            await transaction.RollbackAsync(ct);
        }

        context.ChangeTracker.Clear();
        aggregate = Assert.IsType<TestAggregate>(await firstRepository.GetByIdAsync(1, ct));
        Assert.Equal(10, aggregate.Value);
        Assert.True(await secondRepository.ExistsAsync(entity => entity.Id == 2, ct));
        Assert.Equal(1, await context.Set<OutboxMessage>().CountAsync(ct));
    }

    [Theory]
    [InlineData("success", 1, 1)]
    [InlineData("result", 0, 0)]
    [InlineData("exception", 0, 0)]
    [InlineData("cancellation", 0, 0)]
    [InlineData("early-save", 0, 0)]
    [InlineData("nested", 0, 0)]
    [InlineData("save", 1, 0)]
    [InlineData("commit", 1, 0)]
    public async Task Transaction_owns_save_and_preserves_outbox_atomicity(string outcome, int saves, int committed)
    {
        string? database = Environment.GetEnvironmentVariable("ORDERPRO_PERSISTENCE_TEST_SQL");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(database), "Requires a disposable SQL Server test connection.");
        CancellationToken ct = TestContext.Current.CancellationToken;
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(ct);
        await using var connection = new SqlConnection(database);
        await connection.OpenAsync(ct);
        DbContextOptions<TestContextDb> options = new DbContextOptionsBuilder<TestContextDb>()
            .UseSqlServer(connection)
            .AddInterceptors(new InsertOutboxMessagesInterceptor(), new FailingCommit(outcome == "commit"))
            .Options;
        await using var context = new TestContextDb(options);
        await CreateTablesAsync(context, ct);
        var executor = new EfTransactionExecutor<TestUnitOfWork, TestContextDb>(context);
        int saveCalls = 0;
        context.SavedChanges += (_, _) => saveCalls++;
        context.SaveChangesFailed += (_, _) => saveCalls++;
        int actionCalls = 0;

        Task<Result> RunAsync() => executor.ExecuteAsync(new TestUnitOfWork(context), async token =>
        {
            actionCalls++;
            Assert.Equal(IsolationLevel.Serializable, context.Database.CurrentTransaction!.GetDbTransaction().IsolationLevel);
            var aggregate = new TestAggregate(1);
            aggregate.ChangeValue(outcome == "save" ? -1 : 10);
            context.Add(aggregate);
            switch (outcome)
            {
                case "result":
                    return Result.Failure(Error.Conflict("Test.Failure", "Test failure."));
                case "exception":
                    throw new InvalidOperationException("test failure");
                case "cancellation":
                    await canceled.CancelAsync();
                    token.ThrowIfCancellationRequested();
                    break;
                case "early-save":
                    await context.SaveChangesAsync(token);
                    break;
                case "nested":
                    return await executor.ExecuteAsync(new TestUnitOfWork(context), _ => Task.FromResult(Result.Success()), TransactionIsolation.Serializable, token);
            }

            return Result.Success();
        }, TransactionIsolation.Serializable, canceled.Token);

        switch (outcome)
        {
            case "success":
                Assert.True((await RunAsync()).IsSuccess);
                break;
            case "result":
                Assert.Equal("Test.Failure", (await RunAsync()).Error.Code);
                break;
            case "cancellation":
                await Assert.ThrowsAnyAsync<OperationCanceledException>(RunAsync);
                break;
            case "save":
                DbUpdateException failure = await Assert.ThrowsAsync<DbUpdateException>(RunAsync);
                Assert.Equal(PersistenceFailure.Constraint, PersistenceExceptionClassifier.Classify(failure).Kind);
                break;
            default:
                await Assert.ThrowsAsync<InvalidOperationException>(RunAsync);
                break;
        }

        Assert.Equal(saves, saveCalls);
        Assert.Equal(1, actionCalls);
        Assert.Null(context.Database.CurrentTransaction);
        Assert.False(context.ChangeTracker.HasChanges());
        Assert.Equal(committed, await context.Set<TestAggregate>().CountAsync(ct));
        Assert.Equal(committed, await context.Set<OutboxMessage>().CountAsync(ct));
    }

    [Fact]
    public async Task Transaction_refuses_replay_and_preserves_preexisting_changes()
    {
        string? database = Environment.GetEnvironmentVariable("ORDERPRO_PERSISTENCE_TEST_SQL");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(database), "Requires SQL Server configuration.");
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var context = new TestContextDb(new DbContextOptionsBuilder<TestContextDb>()
            .UseSqlServer(database).Options);
        context.Add(new TestAggregate(1));
        var executor = new EfTransactionExecutor<TestUnitOfWork, TestContextDb>(context);
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(new TestUnitOfWork(context),
            _ => throw new Xunit.Sdk.XunitException("Callback must not run."), TransactionIsolation.Serializable, ct));
        Assert.True(context.ChangeTracker.HasChanges());

        await using var retrying = new TestContextDb(new DbContextOptionsBuilder<TestContextDb>()
            .UseSqlServer(database, sql => sql.EnableRetryOnFailure()).Options);
        var retryingExecutor = new EfTransactionExecutor<TestUnitOfWork, TestContextDb>(retrying);
        await Assert.ThrowsAsync<InvalidOperationException>(() => retryingExecutor.ExecuteAsync(new TestUnitOfWork(retrying),
            _ => throw new Xunit.Sdk.XunitException("Callback must not run."), TransactionIsolation.Serializable, ct));
    }

    private static Task<int> CreateTablesAsync(TestContextDb context, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE #test_aggregate (Id int PRIMARY KEY, Value int NOT NULL CHECK (Value >= 0), Version rowversion NOT NULL);
            CREATE TABLE #test_outbox (
                Id uniqueidentifier PRIMARY KEY, Type nvarchar(500) NOT NULL, Content nvarchar(max) NOT NULL,
                OccurredOnUtc datetime2 NOT NULL, ProcessedOnUtc datetime2 NULL, Error nvarchar(max) NULL,
                AttemptCount int NOT NULL DEFAULT 0, LastAttemptAtUtc datetime2 NULL, NextAttemptAtUtc datetime2 NULL,
                DeadLetteredAtUtc datetime2 NULL);
            """,
            cancellationToken);

    private sealed class FailingCommit(bool enabled) : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction,
            TransactionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default) =>
            enabled ? throw new InvalidOperationException("Test failure before commit.") : ValueTask.FromResult(result);
    }

    private sealed class TestRepository(CommandRepositoryContext<TestContextDb> context)
        : GenericCommandRepository<TestAggregate, int, TestContextDb>(context);

    private interface ITestRepositoryUnitOfWork : ICommandUnitOfWork;

    private sealed class TestUnitOfWork(TestContextDb context) : EfUnitOfWork<TestContextDb>(context), ITestRepositoryUnitOfWork;

    private sealed class TestAggregate(int id) : AggregateRoot<int>(id)
    {
        public int Value { get; private set; }

        public void ChangeValue(int value)
        {
            Value = value;
            Raise(new TestValueChanged());
        }
    }

    private sealed class TestValueChanged : DomainEvent;

    private sealed class TestContextDb(DbContextOptions<TestContextDb> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<TestAggregate>(entity =>
            {
                entity.ToTable("#test_aggregate");
                entity.Property(aggregate => aggregate.Id).ValueGeneratedNever();
                entity.Property<byte[]>("Version").IsRowVersion();
            });
            modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
            modelBuilder.Entity<OutboxMessage>().ToTable("#test_outbox");
        }
    }
}
