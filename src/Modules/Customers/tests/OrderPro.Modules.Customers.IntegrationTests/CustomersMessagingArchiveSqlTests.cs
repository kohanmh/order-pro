using MediatR;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Application.Customers.Commands.RegisterUnverifiedCustomer;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public async Task Unified_customers_backfills_late_receipts_and_runs_with_three_active_messaging_tables()
    {
        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            // EnsureCreated does not exercise migrations. Recreate only this disposable database via the full stream.
            await db.Database.EnsureDeletedAsync(ct);
            await db.GetService<IMigrator>().MigrateAsync("20261222115500_CoverUnifiedInboxClaim", ct);
            await db.Database.OpenConnectionAsync(ct);
            try
            {
                var id = Guid.NewGuid();
                var resource = Guid.NewGuid();
                var pending = Guid.NewGuid();
                var failed = Guid.NewGuid();
                var deadLetter = Guid.NewGuid();
                var processed = Guid.NewGuid();
                var blocked = Guid.NewGuid();
                string key = "late-registration:" + id.ToString("D");
                const string fingerprint = "fixture-fingerprint";
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO customers.CustomerMutationReceipts (Id, [Key], Fingerprint, ResourceId, CreatedAt)
                    VALUES ({id}, CONCAT(NCHAR(9), {key}, NCHAR(160)), {fingerprint}, {resource}, SYSUTCDATETIME());
                    INSERT INTO customers.CustomerMutationReceipts (Id, [Key], Fingerprint, ResourceId, CreatedAt)
                    VALUES ({blocked}, NCHAR(9), {fingerprint}, {resource}, SYSUTCDATETIME());
                    INSERT INTO customers.InboxMessages (Id, Type, Content, OccurredOnUtc, DeadLetteredAtUtc, Error)
                    VALUES ({deadLetter}, N'HistoricalContract', N'fixture', SYSUTCDATETIME(), SYSUTCDATETIME(), N'fixture');
                    INSERT INTO customers.OutboxMessages (Id, Type, Content, OccurredOnUtc, ProcessedOnUtc, Error)
                    VALUES ({pending}, N'DomainContract', N'fixture', SYSUTCDATETIME(), NULL, NULL),
                           ({processed}, N'DomainContract', N'fixture', SYSUTCDATETIME(), SYSUTCDATETIME(), NULL);
                    INSERT INTO customers.ModuleOutboxMessages (Id, Contract, Body, Attempts, FailedAt)
                    VALUES ({failed}, N'HistoricalTransportContract', N'fixture', 2, SYSUTCDATETIME());
                    """, ct);
                string reconciliation = await ReadMessagingSqlAsync("reconciliation", ct);
                string backfill = await ReadMessagingSqlAsync("receipt_backfill", ct);
                string archive = await ReadMessagingSqlAsync("archive_review", ct);
                await ExecuteMessagingSqlAsync(db, reconciliation, ct);

                SqlException noApproval = await Assert.ThrowsAsync<SqlException>(() => ExecuteMessagingSqlAsync(db, backfill, ct));
                Assert.Equal(51003, noApproval.Number);
                await db.Database.ExecuteSqlRawAsync("EXEC sys.sp_set_session_context N'ApproveCustomersReceiptBackfill', 1;", ct);
                await ExecuteMessagingSqlAsync(db, backfill, ct);
                await ExecuteMessagingSqlAsync(db, backfill, ct);
                IdempotencyRecord receipt = await db.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(x => x.Id == id, ct);
                Assert.Equal(key, receipt.IdempotencyKey);
                Assert.Equal(fingerprint, receipt.Fingerprint);
                Assert.Equal(resource, receipt.ResourceId);
                Assert.Equal(receipt.CreatedAtUtc, receipt.CompletedAtUtc);

                SqlException missingApproval = await Assert.ThrowsAsync<SqlException>(() => ExecuteMessagingSqlAsync(db, archive, ct));
                Assert.Equal(51000, missingApproval.Number);
                await db.Database.ExecuteSqlRawAsync("EXEC sys.sp_set_session_context N'ApproveCustomersMessagingArchive', 1;", ct);
                SqlException unresolvedReceipt = await Assert.ThrowsAsync<SqlException>(() => ExecuteMessagingSqlAsync(db, archive, ct));
                Assert.Equal(51002, unresolvedReceipt.Number);

                // Resolve the synthetic ambiguous record by providing its attested canonical key, then rerun the backfill.
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE customers.CustomerMutationReceipts SET [Key] = N'attested-fixture-key' WHERE Id = {blocked};
                    """, ct);
                await ExecuteMessagingSqlAsync(db, backfill, ct);
                SqlException dormantHistory = await Assert.ThrowsAsync<SqlException>(() => ExecuteMessagingSqlAsync(db, archive, ct));
                Assert.Equal(51004, dormantHistory.Number);
                await db.Database.ExecuteSqlRawAsync("EXEC sys.sp_set_session_context N'ApproveCustomersDormantDomainHistory', 1;", ct);
                await ExecuteMessagingSqlAsync(db, archive, ct);
                await ExecuteMessagingSqlAsync(db, archive, ct);
                await db.Database.MigrateAsync(ct);

                string[] active = [.. await db.Database.SqlQueryRaw<string>("""
                    SELECT name AS Value FROM sys.tables
                    WHERE schema_id = SCHEMA_ID(N'customers') AND name IN (
                        N'InboxMessages', N'OutboxMessages', N'IdempotencyRecords', N'InboxMessageConsumers',
                        N'OutboxMessageConsumers', N'ModuleOutboxMessages', N'InboxState', N'OutboxState', N'OutboxMessage',
                        N'CustomerMutationReceipts')

                    """).ToListAsync(ct)];
                Assert.Equal(["IdempotencyRecords", "InboxMessages", "OutboxMessages"], active.Order(StringComparer.Ordinal));
                Assert.Equal(7, await db.Database.SqlQueryRaw<int>("""
                    SELECT COUNT(*) AS Value FROM sys.tables WHERE schema_id = SCHEMA_ID(N'customers_messaging_archive')
                    """).SingleAsync(ct));
                Assert.Equal(1, await db.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS Value FROM customers_messaging_archive.CustomerMutationReceipts WHERE Id = {id}
                        AND ResourceId = {resource}
                    """).SingleAsync(ct));
                Assert.Equal(1, await db.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS Value FROM customers_messaging_archive.ModuleOutboxMessages
                    WHERE Id = {failed} AND FailedAt IS NOT NULL
                    """).SingleAsync(ct));
                Assert.Equal(1, await db.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS Value FROM customers.InboxMessages
                    WHERE Id = {deadLetter} AND Status IS NULL AND DeadLetteredAtUtc IS NOT NULL
                    """).SingleAsync(ct));
                Assert.Equal(2, await db.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS Value FROM customers.OutboxMessages
                    WHERE (Id = {pending} AND ProcessedOnUtc IS NULL OR Id = {processed} AND ProcessedOnUtc IS NOT NULL)
                        AND Status IS NULL
                    """).SingleAsync(ct));

                IBusinessIdempotencyStore<CustomersWriteModule> idempotency = scope.ServiceProvider.GetRequiredService<IBusinessIdempotencyStore<CustomersWriteModule>>();
                var historical = new IdempotencyIdentity("customers-mutation", "module", key);
                var operation = new BusinessIdempotencyRequest(new IdempotencyIdentity("customers.fixture", "module", key),
                    "v2-fingerprint", historical, [fingerprint]);
                Assert.Equal(resource, (await idempotency.InspectAsync(operation, ct)).ResourceId);
                Assert.Equal(resource, (await idempotency.InspectAsync(operation with { RecordId = id }, ct)).ResourceId);
                Assert.Equal(BusinessIdempotencyStatus.Conflict,
                    (await idempotency.InspectAsync(operation with { HistoricalFingerprints = ["different"] }, ct)).Status);
                Assert.Equal(BusinessIdempotencyStatus.Conflict,
                    (await idempotency.InspectAsync(operation with { RecordId = Guid.NewGuid() }, ct)).Status);

                var registration = new RegisterUnverifiedCustomerCommand(Guid.NewGuid(), Guid.NewGuid(), "Fixture", "Customer");
                ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
                Result<Guid> first = await sender.Send(registration, ct);
                Result<Guid> replay = await sender.Send(registration, ct);
                Assert.True(first.IsSuccess);
                Assert.True(replay.IsSuccess);
                Assert.Equal(first.Value, replay.Value);
                Assert.Equal(first.Value, (await db.Set<IdempotencyRecord>().AsNoTracking()
                    .SingleAsync(record => record.Id == registration.EventId, ct)).ResourceId);
                IdempotencyRecord newReceipt = await db.Set<IdempotencyRecord>().AsNoTracking()
                    .SingleAsync(record => record.Id == registration.EventId, ct);
                Assert.StartsWith("v2:", newReceipt.Fingerprint, StringComparison.Ordinal);
                string previousJsonFingerprint = Convert.ToHexStringLower(SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
                    new object?[] { null, registration.UserId, registration.FirstName.Trim(), registration.LastName.Trim() })));
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE customers.IdempotencyRecords SET Fingerprint={previousJsonFingerprint} WHERE Id={registration.EventId}", ct);
                Assert.Equal(previousJsonFingerprint, (await db.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(record => record.Id == registration.EventId, ct)).Fingerprint);
                db.ChangeTracker.Clear();
                Assert.Equal(first.Value, (await sender.Send(registration, ct)).Value);
                Assert.Equal(CustomerErrors.IdempotencyConflict, (await sender.Send(registration with { FirstName = "changed" }, ct)).Error);
                Assert.Equal(previousJsonFingerprint, (await db.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(record => record.Id == registration.EventId, ct)).Fingerprint);
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }
        }, configureSettings: settings =>
        {
            settings["Customers:Messaging:Unified:Enabled"] = "true";
            settings["Customers:Messaging:Unified:ReadLegacyReceipts"] = "false";
        });
    }

    [Fact]
    public Task Historical_replay_requires_actor_evidence_when_the_operation_depends_on_actor() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
            ModuleIdempotencyStore<CustomersDbContext> store =
                services.GetRequiredService<ModuleIdempotencyStore<CustomersDbContext>>();
            ISender sender = services.GetRequiredService<ISender>();

            var actor = Guid.NewGuid();
            var create = new CreateCustomerCommand(actor, "FIXTURE", "Fixture customer", "historical-create", "", "");
            var registration = new RegisterUnverifiedCustomerCommand(Guid.NewGuid(), actor, "Fixture", "User");
            var historicalCustomer = Guid.NewGuid();
            // V1 joined the 16 payload fields and omitted the actor.
            string createFingerprint = LegacyFingerprint("FIXTURE|Fixture customer||||||||||||0||True");
            store.StageCompleted(Guid.NewGuid(), new IdempotencyIdentity("customers-mutation", "module", create.IdempotencyKey),
                createFingerprint, historicalCustomer, DateTime.UtcNow);
            store.StageCompleted(registration.EventId,
                new IdempotencyIdentity("customers-mutation", "module", $"user-registered:{registration.EventId:D}"),
                LegacyFingerprint($"{actor:D}|Fixture|User"), historicalCustomer, DateTime.UtcNow);
            await services.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);

            var otherActor = Guid.NewGuid();
            Assert.Equal(CustomerErrors.IdempotencyConflict, (await sender.Send(create, ct)).Error);
            Assert.Equal(CustomerErrors.IdempotencyConflict, (await sender.Send(create with { ActorUserId = otherActor }, ct)).Error);
            Assert.Equal(historicalCustomer, (await sender.Send(registration, ct)).Value);
            Assert.Equal(CustomerErrors.IdempotencyConflict,
                (await sender.Send(registration with { UserId = otherActor }, ct)).Error);

            Assert.Empty(await db.Set<Customer>().ToListAsync(ct));
            Assert.Equal(2, await db.Set<IdempotencyRecord>().CountAsync(ct));
        });

    private static string LegacyFingerprint(string payload) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));

    private static async Task ExecuteMessagingSqlAsync(CustomersDbContext db, string sql, CancellationToken ct)
    {
        using var command = (SqlCommand)db.Database.GetDbConnection().CreateCommand();
#pragma warning disable CA2100 // Executes only the checked-in Customers migration review scripts.
        command.CommandText = sql;
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<string> ReadMessagingSqlAsync(string suffix, CancellationToken ct)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "OrderPro.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return await File.ReadAllTextAsync(Path.Combine(directory.FullName, "scripts", "migrations", "Customers",
            $"20261221092500_UnifiedCustomersMessaging_{suffix}.sql"), ct);
    }
}
