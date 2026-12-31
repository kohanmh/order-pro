using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Domain.Orders.Events;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Ordering.IntegrationEvents;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class OrderingLegacyMigrationTests
{
    [Fact]
    public async Task Legacy_receipts_and_dead_letters_are_preserved_and_pending_outbox_stops_cutover()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_ORDERING_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(configured))
        {
            Assert.Skip("ORDERPRO_ORDERING_TEST_SQLSERVER is not set.");
        }
        CancellationToken ct = TestContext.Current.CancellationToken;
        var masterBuilder = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
        string database = $"OrderPro_OrderingMigration_{Guid.NewGuid():N}";
        var settings = new SqlConnectionStringBuilder(masterBuilder.ConnectionString) { InitialCatalog = database };
        await using var master = new SqlConnection(masterBuilder.ConnectionString);
        await master.OpenAsync(ct);
        try
        {
            DbContextOptions<OrderingDbContext> options = new DbContextOptionsBuilder<OrderingDbContext>()
                .UseSqlServer(settings.ConnectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "ordering")).Options;
            await using var context = new OrderingDbContext(options);
            IMigrator migrator = context.GetService<IMigrator>();
            await migrator.MigrateAsync("20261209110000_AddVolumeGiftPurchaseFingerprint", ct);
            Guid actor = Guid.NewGuid(), cart = Guid.NewGuid(), order = Guid.NewGuid(), receipt = Guid.NewGuid();
            var payload = new { CartId = cart, PaymentMethodId = Guid.NewGuid() };
            string key = RoutingOperationGuard.ScopedKey(actor, "legacy-checkout").Value;
            // Independent pre-cutover algorithm (default JSON serializer + uppercase SHA-256).
            string fingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload))));
            var dead = new OrderSubmittedDomainEvent(order);
            var pending = new OrderSubmittedDomainEvent(order);
            var received = new OrderCancellationRequestedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, order, "fixture");
            await using var sql = new SqlConnection(settings.ConnectionString);
            await sql.OpenAsync(ct);
            await sql.ExecuteAsync(new CommandDefinition("""
                INSERT ordering.RoutingOperations (Id, Operation, IdempotencyKey, RequestFingerprint, ResourceId, CreatedAtUtc)
                VALUES (@receipt, N'checkout_cart', @key, @fingerprint, @order, SYSUTCDATETIME());
                INSERT ordering.OutboxMessages (Id, Type, Content, OccurredOnUtc, DeadLetteredAtUtc, AttemptCount)
                VALUES (@deadId, N'OrderSubmittedDomainEvent', @deadJson, SYSUTCDATETIME(), SYSUTCDATETIME(), 4),
                       (@pendingId, N'OrderSubmittedDomainEvent', @pendingJson, SYSUTCDATETIME(), NULL, 0);
                INSERT ordering.InboxMessages (Id, Type, Content, OccurredOnUtc, ProcessedOnUtc)
                VALUES (@inboxId, N'OrderCancellationRequestedIntegrationEvent', @inboxJson, SYSUTCDATETIME(), SYSUTCDATETIME());
                INSERT ordering.InboxMessageConsumers (InboxMessageId, Name)
                VALUES (@inboxId, N'OrderCancellationRequestedIntegrationEventHandler');
                """, new { receipt, key, fingerprint, order, deadId = dead.Id, deadJson = JsonSerializer.Serialize(dead),
                    pendingId = pending.Id, pendingJson = JsonSerializer.Serialize(pending), inboxId = received.Id, inboxJson = JsonSerializer.Serialize(received) }, cancellationToken: ct));

            SqlException blocked = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(null, ct));
            Assert.Equal(51261, blocked.Number);
            await sql.ExecuteAsync(new CommandDefinition("UPDATE ordering.OutboxMessages SET ProcessedOnUtc=SYSUTCDATETIME() WHERE Id=@id;",
                new { id = pending.Id }, cancellationToken: ct));
            var duplicate = Guid.NewGuid();
            await sql.ExecuteAsync(new CommandDefinition("""
                INSERT ordering.RoutingOperations (Id, Operation, IdempotencyKey, RequestFingerprint, ResourceId, CreatedAtUtc)
                VALUES (@duplicate, N'checkout_cart', @key, @fingerprint, @order, SYSUTCDATETIME());
                """, new { duplicate, key, fingerprint, order }, cancellationToken: ct));
            Assert.Equal(51266, (await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(null, ct))).Number);
            Assert.Equal(2, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM ordering.RoutingOperations WHERE Operation=N'checkout_cart' AND IdempotencyKey=@key;", new { key }, cancellationToken: ct)));
            Assert.Equal(0, await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ordering.IdempotencyRecords;"));
            await sql.ExecuteAsync(new CommandDefinition("DELETE ordering.RoutingOperations WHERE Id=@duplicate;", new { duplicate }, cancellationToken: ct));
            await migrator.MigrateAsync(null, ct);
            Assert.False(context.Database.HasPendingModelChanges());
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM ordering.IdempotencyRecords
                WHERE Id=@receipt AND OperationName=N'checkout_cart' AND ScopeKey=N'global'
                AND IdempotencyKey=@key AND Fingerprint COLLATE Latin1_General_100_BIN2=@fingerprint
                AND ResourceId=@order AND ResultVersion=1 AND CompletedAtUtc IS NOT NULL;
                """, new { receipt, key, fingerprint, order }, cancellationToken: ct)));
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM ordering.OutboxMessages WHERE Id=@id AND EventId=@id AND EventKind=0 AND Status=6
                AND Type=N'OrderPro.Modules.Ordering.Domain.Orders.Events.OrderSubmittedDomainEvent' AND AttemptCount=4;
                """, new { id = dead.Id }, cancellationToken: ct)));
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM ordering.InboxMessages WHERE MessageId=@id AND EventId=@id AND Status=3
                AND HandlerKey=N'ordering.cancellation-requested';
                """, new { id = received.Id }, cancellationToken: ct)));
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ordering_messaging_archive.RoutingOperations"));
            Result<EvaluatedIdempotency> replay = await CartIdempotency.EvaluateSharedAsync(
                OrderingPersistenceFixture.Idempotency(context), actor, "checkout_cart", "legacy-checkout", payload, ct);
            Assert.True(replay.IsSuccess);
            Assert.True(replay.Value.ShouldReplay);
            Assert.Equal(order, replay.Value.ResourceId);
        }
        finally
        {
            SqlConnection.ClearAllPools();
            if (await master.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.databases WHERE name=@database", new { database }) != 0)
            {
                await master.ExecuteAsync($"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}];");
            }
        }
    }
}
