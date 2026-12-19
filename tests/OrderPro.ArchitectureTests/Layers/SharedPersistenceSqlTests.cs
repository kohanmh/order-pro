using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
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
        await using var context = new TestContextDb(options);
        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE #test_aggregate (Id int PRIMARY KEY, Value int NOT NULL, Version rowversion NOT NULL);
            CREATE TABLE #test_outbox (
                Id uniqueidentifier PRIMARY KEY, Type nvarchar(500) NOT NULL, Content nvarchar(max) NOT NULL,
                OccurredOnUtc datetime2 NOT NULL, ProcessedOnUtc datetime2 NULL, Error nvarchar(max) NULL,
                AttemptCount int NOT NULL DEFAULT 0, LastAttemptAtUtc datetime2 NULL, NextAttemptAtUtc datetime2 NULL,
                DeadLetteredAtUtc datetime2 NULL);
            """,
            ct);

        var firstRepository = new TestRepository(context);
        var secondRepository = new TestRepository(context);
        var unitOfWork = new TestUnitOfWork(context);

        firstRepository.Add(new TestAggregate(1));
        secondRepository.Add(new TestAggregate(2));
        Assert.False(await firstRepository.ExistsAsync(entity => entity.Id == 1, ct));
        await unitOfWork.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        TestAggregate aggregate = Assert.IsType<TestAggregate>(await firstRepository.GetByIdAsync(1, ct));
        Assert.Same(aggregate, await secondRepository.GetByIdAsync(1, ct));
        await using var staleContext = new TestContextDb(options);
        var staleRepository = new TestRepository(staleContext);
        TestAggregate stale = Assert.IsType<TestAggregate>(await staleRepository.GetByIdAsync(1, ct));
        aggregate.ChangeValue(10);
        await unitOfWork.SaveChangesAsync(ct);
        stale.ChangeValue(30);
        var staleUnitOfWork = new TestUnitOfWork(staleContext);
        DbUpdateConcurrencyException conflict = await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => staleUnitOfWork.SaveChangesAsync(ct));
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

    private sealed class TestRepository(TestContextDb context)
        : GenericRepository<TestAggregate, int, TestContextDb>(context);

    private sealed class TestUnitOfWork(TestContextDb context) : EfUnitOfWork<TestContextDb>(context);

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
