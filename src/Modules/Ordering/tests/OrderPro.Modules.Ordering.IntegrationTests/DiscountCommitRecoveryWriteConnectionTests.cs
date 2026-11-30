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
                        Error nvarchar(max) NULL);
                    CREATE TABLE [ordering].OutboxMessageConsumers (
                        OutboxMessageId uniqueidentifier NOT NULL,
                        Name nvarchar(500) NOT NULL,
                        PRIMARY KEY (OutboxMessageId, Name));
                    CREATE USER [RecoveryReader] WITHOUT LOGIN;
                    GRANT SELECT ON SCHEMA::[ordering] TO [RecoveryReader];
                    INSERT INTO [ordering].Orders (Id, DiscountReservationId)
                    VALUES (@OrderId, @ReservationId);
                    INSERT INTO [ordering].OutboxMessages
                        (Id, [Type], Content, DeadLetteredAtUtc, AttemptCount)
                    VALUES (@MessageId, 'OrderSubmittedDomainEvent', @Content, SYSUTCDATETIME(), 5);
                    """,
                    new { OrderId = orderId, ReservationId = reservationId, MessageId = messageId,
                        Content = $"{{\"OrderId\":\"{orderId}\"}}" });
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
                DiscountCommitRecoveryStore recovery = new(context);
                DiscountCommitRecoveryMessage? found = await recovery.FindDeadLetterAsync(messageId, cancellationToken);
                Assert.NotNull(found);
                Assert.Equal(orderId, found.OrderId);
                Assert.Equal(reservationId, found.ReservationId);
                Assert.True(await recovery.TryRequeueAsync(messageId, orderId, reservationId, cancellationToken));
                Assert.False(await recovery.TryRequeueAsync(messageId, orderId, reservationId, cancellationToken));

                var decorated = new CountingOrderSubmittedHandler();
                var idempotent = new IdempotentDomainEventHandler<OrderSubmittedDomainEvent>(decorated, context);
                var submitted = new OrderSubmittedDomainEvent(orderId);
                await idempotent.Handle(submitted, cancellationToken);
                await idempotent.Handle(submitted, cancellationToken);
                Assert.Equal(1, decorated.Calls);
            }

            await using var verify = new SqlConnection(testBuilder.ConnectionString);
            int requeued = await verify.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM [ordering].OutboxMessages WHERE Id = @MessageId AND DeadLetteredAtUtc IS NULL AND AttemptCount = 0",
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
