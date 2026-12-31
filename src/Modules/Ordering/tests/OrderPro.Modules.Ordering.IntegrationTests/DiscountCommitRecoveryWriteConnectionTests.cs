using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Infrastructure.Orders;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Abstractions.DiscountRecovery;
using OrderPro.Modules.Ordering.Domain.Orders.Events;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Ordering.Infrastructure.Outbox;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class DiscountCommitRecoveryWriteConnectionTests
{
    [Fact]
    public async Task Recovery_uses_write_connection_when_read_connection_rejects_updates()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_RECOVERY_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(configured))
        {
            Assert.Skip("ORDERPRO_RECOVERY_TEST_SQLSERVER is not set.");
            return;
        }

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var masterBuilder = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
        string databaseName = $"OrderPro_Recovery_Test_{Guid.NewGuid():N}";
        var testBuilder = new SqlConnectionStringBuilder(masterBuilder.ConnectionString)
        {
            InitialCatalog = databaseName
        };
        await using var master = new SqlConnection(masterBuilder.ConnectionString);
        await master.OpenAsync(cancellationToken);
        await master.ExecuteAsync($"CREATE DATABASE [{databaseName}]");
        try
        {
            var orderId = Guid.NewGuid();
            var reservationId = Guid.NewGuid();
            var messageId = Guid.NewGuid();
            await using (var setup = new SqlConnection(testBuilder.ConnectionString))
            {
                await setup.OpenAsync(cancellationToken);
                await setup.ExecuteAsync("CREATE SCHEMA [ordering]");
                await setup.ExecuteAsync(
                    """
                    CREATE TABLE [ordering].Orders (
                        Id uniqueidentifier NOT NULL PRIMARY KEY,
                        DiscountReservationId uniqueidentifier NULL);
                    CREATE TABLE [ordering].OutboxMessages (
                        Id uniqueidentifier NOT NULL PRIMARY KEY,
                        [Type] nvarchar(500) NOT NULL,
                        Content nvarchar(max) NOT NULL,
                        ProcessedOnUtc datetime2 NULL,
                        DeadLetteredAtUtc datetime2 NULL,
                        NextAttemptAtUtc datetime2 NULL,
                        AttemptCount int NOT NULL,
                        Error nvarchar(max) NULL, EventKind tinyint NULL, Status tinyint NULL, LeaseId uniqueidentifier NULL, LeaseUntilUtc datetime2 NULL, LastAttemptAtUtc datetime2 NULL, OccurredOnUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME());
                    CREATE TABLE [ordering].OutboxMessageConsumers (
                        OutboxMessageId uniqueidentifier NOT NULL,
                        Name nvarchar(500) NOT NULL,
                        PRIMARY KEY (OutboxMessageId, Name));
                    CREATE USER [RecoveryReader] WITHOUT LOGIN;
                    GRANT SELECT ON SCHEMA::[ordering] TO [RecoveryReader];
                    INSERT INTO [ordering].Orders (Id, DiscountReservationId)
                    VALUES (@OrderId, @ReservationId);
                    INSERT INTO [ordering].OutboxMessages
                        (Id, [Type], Content, DeadLetteredAtUtc, AttemptCount, EventKind, Status)
                    VALUES (@MessageId, 'OrderPro.Modules.Ordering.Domain.Orders.Events.OrderSubmittedDomainEvent', @Content, SYSUTCDATETIME(), 5, 0, 6);
                    """,
                    new { OrderId = orderId, ReservationId = reservationId, MessageId = messageId,
                        Content = JsonSerializer.Serialize(new OrderSubmittedDomainEvent(orderId) { Id = messageId }, JsonSerializerOptions.Web) });
            }

            var readBuilder = new SqlConnectionStringBuilder(testBuilder.ConnectionString) { Pooling = false };
            await using (var read = new SqlConnection(readBuilder.ConnectionString))
            {
                await read.OpenAsync(cancellationToken);
                await read.ExecuteAsync("EXECUTE AS USER = 'RecoveryReader'");
                await Assert.ThrowsAsync<SqlException>(() => read.ExecuteAsync(
                    "UPDATE [ordering].OutboxMessages SET AttemptCount = 0 WHERE Id = @MessageId",
                    new { MessageId = messageId }));
            }

            DbContextOptions<OrderingDbContext> options = new DbContextOptionsBuilder<OrderingDbContext>()
                .UseSqlServer(testBuilder.ConnectionString).Options;
            await using (var context = new OrderingDbContext(options))
            {
                var owner = new OrderingUnitOfWork(context);
                var shared = new UnifiedMessagingRecovery<OrderingDbContext>(context, owner,
                    new ModuleIdempotencyStore<OrderingDbContext>(context), NullLogger<UnifiedMessagingRecovery<OrderingDbContext>>.Instance);
                DiscountCommitRecoveryStore recovery = new(shared, new OrderCommandRepository(OrderingPersistenceFixture.RepositoryContext(context)));
                DiscountCommitRecoveryMessage? found = await recovery.FindDeadLetterAsync(messageId, cancellationToken);
                Assert.NotNull(found);
                Assert.Equal(orderId, found.OrderId);
                Assert.Equal(reservationId, found.ReservationId);
                Assert.False(await recovery.TryRequeueAsync(messageId, orderId, Guid.NewGuid(), cancellationToken));
                Assert.True(await recovery.TryRequeueAsync(messageId, orderId, reservationId, cancellationToken));
                Assert.False(await recovery.TryRequeueAsync(messageId, orderId, reservationId, cancellationToken));

                var decorated = new CountingOrderSubmittedHandler();
                var routes = new ModuleMessagingRoutes("ordering");
                routes.AddDomainHandler<OrderSubmittedDomainEvent, CountingOrderSubmittedHandler>();
                using ServiceProvider provider = new ServiceCollection().AddSingleton(decorated).BuildServiceProvider();
                var processor = new UnifiedDomainOutboxProcessor<OrderingDbContext, IUnitOfWork>(
                    context, owner, provider, routes, new ModuleMessagingOptions(),
                    new ModuleInboxTransactionExecutor<OrderingDbContext, IUnitOfWork>(context, owner));
                await processor.ProcessAsync(cancellationToken);
                await processor.ProcessAsync(cancellationToken);
                Assert.Equal(1, decorated.Calls);
            }

            await using var verify = new SqlConnection(testBuilder.ConnectionString);
            int requeued = await verify.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM [ordering].OutboxMessages WHERE Id = @MessageId AND DeadLetteredAtUtc IS NULL AND AttemptCount = 1 AND Status=2 AND ProcessedOnUtc IS NOT NULL",
                new { MessageId = messageId });
            Assert.Equal(1, requeued);
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await master.ExecuteAsync($"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE");
            await master.ExecuteAsync($"DROP DATABASE [{databaseName}]");
        }
    }

    private sealed class CountingOrderSubmittedHandler : DomainEventHandler<OrderSubmittedDomainEvent>
    {
        public int Calls { get; private set; }

        public override Task Handle(OrderSubmittedDomainEvent domainEvent,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }
}
