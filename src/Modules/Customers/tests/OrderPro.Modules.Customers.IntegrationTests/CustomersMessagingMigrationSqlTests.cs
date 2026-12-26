using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed class CustomersMessagingMigrationSqlTests
{
    private const string PreviousMigration = "20261215120000_AddStoreRoleCode";
    private const string CoveringInboxClaim = "20261222115500_CoverUnifiedInboxClaim";
    private const string BeforeCoveringInboxClaim = "20261221120751_IndexUnifiedOutboxClaim";

    [Fact]
    public async Task Outbox_migration_round_trips_and_both_module_modes_match_the_snapshot()
    {
        string? database = Environment.GetEnvironmentVariable("ORDERPRO_READ_TEST_SQL");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(database), "Requires SQL Server with permission to create a disposable database.");
        var connection = new SqlConnectionStringBuilder(database)
        {
            InitialCatalog = $"OrderProMessagingMigration16560_{Guid.NewGuid():N}",
            Pooling = false
        };
        CancellationToken ct = TestContext.Current.CancellationToken;
        using var legacyConfiguration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = CustomersSqlFixture.ReadConnectionString(connection.InitialCatalog),
            ["ConnectionStrings:WriteDatabase"] = connection.ConnectionString
        };
        using var newConfiguration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = CustomersSqlFixture.ReadConnectionString(connection.InitialCatalog),
            ["ConnectionStrings:WriteDatabase"] = connection.ConnectionString,
            ["Customers:Messaging:Unified:Enabled"] = "true"
        };

        await using ServiceProvider legacyProvider = CreateProvider(legacyConfiguration);
        await using ServiceProvider newProvider = CreateProvider(newConfiguration);
        await using AsyncServiceScope legacyScope = legacyProvider.CreateAsyncScope();
        await using AsyncServiceScope newScope = newProvider.CreateAsyncScope();
        CustomersDbContext legacy = legacyScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
        CustomersDbContext consumer = newScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
        string target = Assert.Single(legacy.Database.GetMigrations(),
            migration => migration.EndsWith("_AddCustomersMassTransitOutbox", StringComparison.Ordinal));
        string moduleOutbox = Assert.Single(legacy.Database.GetMigrations(),
            migration => migration.EndsWith("_AddCustomersModuleTransactionalOutbox", StringComparison.Ordinal));
        string sqlClock = Assert.Single(legacy.Database.GetMigrations(),
            migration => migration.EndsWith("_UseSqlClockForCustomersModuleOutbox", StringComparison.Ordinal));
        IMigrator migrations = legacy.GetService<IMigrator>();

        try
        {
            await migrations.MigrateAsync(PreviousMigration, ct);
            await legacy.Database.ExecuteSqlRawAsync("""
                INSERT INTO customers.InboxMessages (Id, Type, Content, OccurredOnUtc)
                VALUES ('8ab71cc1-318c-4261-89b1-38d1f6b7cd84', N'Fixture', N'{{}}', SYSUTCDATETIME());
                INSERT INTO customers.OutboxMessages (Id, Type, Content, OccurredOnUtc)
                VALUES ('82cf1d6a-2158-4335-81e4-f65d429e7a7a', N'Fixture', N'{{}}', SYSUTCDATETIME());
                """, ct);

            await migrations.MigrateAsync(target, ct);
            Assert.False(legacy.Database.HasPendingModelChanges());
            Assert.False(consumer.Database.HasPendingModelChanges());
            await AssertSchemaAsync(consumer, expected: true, ct);

            await migrations.MigrateAsync(PreviousMigration, ct);
            await AssertSchemaAsync(legacy, expected: false, ct);
            Assert.DoesNotContain(target, await legacy.Database.GetAppliedMigrationsAsync(ct));

            await migrations.MigrateAsync(CoveringInboxClaim, ct);
            await AssertSchemaAsync(consumer, expected: true, ct);
            await AssertInboxClaimIndexAsync(consumer, covering: true, ct);
            await migrations.MigrateAsync(BeforeCoveringInboxClaim, ct);
            await AssertInboxClaimIndexAsync(consumer, covering: false, ct);
            await migrations.MigrateAsync(CoveringInboxClaim, ct);
            await AssertInboxClaimIndexAsync(consumer, covering: true, ct);
            await AssertSchemaAsync(consumer, expected: true, ct);
            Assert.Contains(target, await consumer.Database.GetAppliedMigrationsAsync(ct));
            await AssertModuleOutboxAsync(consumer, expected: true, ct);
            await migrations.MigrateAsync(target, ct);
            await AssertModuleOutboxAsync(legacy, expected: false, ct);
            await AssertSchemaAsync(legacy, expected: true, ct);
            await migrations.MigrateAsync(moduleOutbox, ct);
            await AssertModuleOutboxAsync(consumer, expected: true, ct);
            Assert.Equal(0, await CountDatabaseClockDefaultsAsync(consumer, ct));
            await migrations.MigrateAsync(sqlClock, ct);
            Assert.Equal(2, await CountDatabaseClockDefaultsAsync(consumer, ct));
            await migrations.MigrateAsync(moduleOutbox, ct);
            Assert.Equal(0, await CountDatabaseClockDefaultsAsync(consumer, ct));
            await migrations.MigrateAsync(sqlClock, ct);
            Assert.Equal(2, await CountDatabaseClockDefaultsAsync(consumer, ct));
            await AssertSchemaAsync(consumer, expected: true, ct);
            Assert.False(legacy.Database.HasPendingModelChanges());
            Assert.False(consumer.Database.HasPendingModelChanges());
        }
        finally
        {
            await legacy.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    private static ServiceProvider CreateProvider(IConfiguration configuration) => new ServiceCollection()
        .AddLogging()
        .AddSingleton<InsertOutboxMessagesInterceptor>()
        .AddCustomersModule(configuration)
        .BuildServiceProvider(validateScopes: true);

    private static Task<int> CountDatabaseClockDefaultsAsync(CustomersDbContext context, CancellationToken ct) =>
        context.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*) AS [Value] FROM sys.default_constraints
            WHERE parent_object_id = OBJECT_ID(N'customers.ModuleOutboxMessages')
              AND LOWER(definition) LIKE N'%sysutcdatetime()%'
            """).SingleAsync(ct);

    private static async Task AssertInboxClaimIndexAsync(CustomersDbContext context, bool covering, CancellationToken ct)
    {
        const string coveringIndex = "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id";
        const string previousIndex = "IX_InboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc";
        List<InboxIndexColumn> columns = await context.Database.SqlQuery<InboxIndexColumn>($"""
            SELECT idx.name AS IndexName, col.name AS ColumnName, CONVERT(int, ic.key_ordinal) AS KeyOrdinal,
                ic.is_included_column AS IsIncluded
            FROM sys.indexes idx
            JOIN sys.index_columns ic ON ic.object_id=idx.object_id AND ic.index_id=idx.index_id
            JOIN sys.columns col ON col.object_id=ic.object_id AND col.column_id=ic.column_id
            WHERE idx.object_id=OBJECT_ID(N'customers.InboxMessages')
                AND idx.name IN ({coveringIndex}, {previousIndex})
                AND (ic.key_ordinal > 0 OR ic.is_included_column=1)
            """).ToListAsync(ct);
        Assert.Equal(covering ? coveringIndex : previousIndex, Assert.Single(columns.Select(x => x.IndexName).Distinct()));
        Assert.Equal(covering ? ["NextAttemptAtUtc", "OccurredOnUtc", "Id"] : ["Status", "NextAttemptAtUtc", "OccurredOnUtc"],
            columns.Where(x => !x.IsIncluded).OrderBy(x => x.KeyOrdinal).Select(x => x.ColumnName));
        Assert.Equal(covering ? ["AttemptCount", "LeaseUntilUtc", "Status"] : [],
            columns.Where(x => x.IsIncluded).Select(x => x.ColumnName).Order(StringComparer.Ordinal));
    }

    private sealed record InboxIndexColumn(string IndexName, string ColumnName, int KeyOrdinal, bool IsIncluded);

    private static async Task AssertModuleOutboxAsync(CustomersDbContext context, bool expected, CancellationToken ct)
    {
        string[] indexes = [.. await context.Database.SqlQueryRaw<string>("""
            SELECT name AS Value FROM sys.indexes WHERE object_id = OBJECT_ID(N'customers.ModuleOutboxMessages')
            """).ToListAsync(ct)];
        Assert.Equal(expected
            ? ["IX_ModuleOutboxMessages_AvailableAt_EnqueuedAt", "IX_ModuleOutboxMessages_DeliveredAt", "PK_ModuleOutboxMessages"]
            : [], indexes.Order(StringComparer.Ordinal));
    }

    private static async Task AssertSchemaAsync(CustomersDbContext context, bool expected, CancellationToken ct)
    {
        string[] tables = [.. await context.Database.SqlQueryRaw<string>("""
            SELECT name AS Value
            FROM sys.tables
            WHERE schema_id = SCHEMA_ID(N'customers')
              AND name IN (N'InboxState', N'OutboxState', N'OutboxMessage');
            """).ToListAsync(ct)];
        Assert.Equal(expected ? ["InboxState", "OutboxMessage", "OutboxState"] : [], tables.Order(StringComparer.Ordinal));
        Assert.Equal(1, await context.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM customers.InboxMessages").SingleAsync(ct));
        Assert.Equal(1, await context.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM customers.OutboxMessages").SingleAsync(ct));

        if (!expected)
        {
            return;
        }

        string[] constraints = [.. await context.Database.SqlQueryRaw<string>("""
            SELECT name AS Value FROM sys.objects
            WHERE schema_id = SCHEMA_ID(N'customers')
              AND parent_object_id IN (OBJECT_ID(N'customers.InboxState'), OBJECT_ID(N'customers.OutboxState'), OBJECT_ID(N'customers.OutboxMessage'))
              AND type IN (N'PK', N'UQ', N'F');
            """).ToListAsync(ct)];
        Assert.Equal(
        [
            "AK_InboxState_MessageId_ConsumerId", "FK_OutboxMessage_InboxState_InboxMessageId_InboxConsumerId",
            "FK_OutboxMessage_OutboxState_OutboxId", "PK_InboxState", "PK_OutboxMessage", "PK_OutboxState"
        ], constraints.Order(StringComparer.Ordinal));

        string[] indexes = [.. await context.Database.SqlQueryRaw<string>("""
            SELECT CONCAT(name, N'|', is_unique, N'|', filter_definition) AS Value
            FROM sys.indexes
            WHERE object_id IN (OBJECT_ID(N'customers.InboxState'), OBJECT_ID(N'customers.OutboxState'), OBJECT_ID(N'customers.OutboxMessage'))
              AND is_primary_key = 0 AND is_unique_constraint = 0;
            """).ToListAsync(ct)];
        Assert.Equal(6, indexes.Length);
        Assert.Contains("IX_InboxState_Delivered|0|", indexes);
        Assert.Contains("IX_OutboxState_Created|0|", indexes);
        Assert.Contains(indexes, value => value.StartsWith("IX_OutboxMessage_InboxMessageId_InboxConsumerId_SequenceNumber|1|", StringComparison.Ordinal)
            && value.Contains("[InboxMessageId] IS NOT NULL", StringComparison.Ordinal)
            && value.Contains("[InboxConsumerId] IS NOT NULL", StringComparison.Ordinal));
        Assert.Contains(indexes, value => value.StartsWith("IX_OutboxMessage_OutboxId_SequenceNumber|1|", StringComparison.Ordinal)
            && value.Contains("[OutboxId] IS NOT NULL", StringComparison.Ordinal));
    }
}
