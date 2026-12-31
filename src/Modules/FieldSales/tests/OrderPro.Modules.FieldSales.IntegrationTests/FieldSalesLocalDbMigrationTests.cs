using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.IntegrationTests;

public sealed class FieldSalesLocalDbMigrationTests
{
    private const string AppliedMigration = "20261201081453_Create Database";
    private const string Server = @"(localdb)\MSSQLLocalDB";

    [Fact]
    public async Task FreshInstallRecordsBothMigrations()
    {
        if (Environment.GetEnvironmentVariable("ORDERPRO_RUN_LOCALDB_MIGRATION_TEST") != "1")
        {
            Assert.Skip("Opt in with ORDERPRO_RUN_LOCALDB_MIGRATION_TEST=1 on a Windows host with SQL Server LocalDB.");
        }

        string suffix = Guid.NewGuid().ToString("N")[..12];
        string freshName = $"OrderPro_FieldSales_Fresh_{suffix}";

        try
        {
            await using FieldSalesDbContext fresh = CreateContext(freshName);
            CancellationToken ct = TestContext.Current.CancellationToken;
            IMigrator migrator = fresh.GetService<IMigrator>();
            await migrator.MigrateAsync(AppliedMigration, ct);
            await fresh.Database.ExecuteSqlRawAsync("""
                INSERT [fieldsales].[SalesLines] (Id, Name, Code, IsActive, CreatedAtUtc, UpdatedAtUtc)
                VALUES (NEWID(), N'Legacy fixture', N'LEGACY-FIX', 1, SYSUTCDATETIME(), SYSUTCDATETIME());
                """, ct);
            await migrator.MigrateAsync(cancellationToken: ct);
            Assert.Equal([AppliedMigration, "20261231195245_UnifyFieldSalesInfrastructure"], await ReadHistoryAsync(freshName));
            Assert.Equal(1, await fresh.Set<OrderPro.Modules.FieldSales.Domain.SalesLines.SalesLine>().CountAsync(x => x.Code == "LEGACY-FIX", ct));
            await fresh.Database.ExecuteSqlRawAsync("""
                INSERT [fieldsales].[IdempotencyRecords] (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResultVersion)
                VALUES (NEWID(), N'fixture', N'fixture', N'fixture', 'fixture', 1);
                """, ct);
            SqlException guard = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(AppliedMigration, ct));
            Assert.Equal(51000, guard.Number);
            await fresh.Database.ExecuteSqlRawAsync("DELETE FROM [fieldsales].[IdempotencyRecords] WHERE OperationName=N'fixture';", ct);
            await migrator.MigrateAsync(AppliedMigration, ct);
            Assert.Equal([AppliedMigration], await ReadHistoryAsync(freshName));
            await migrator.MigrateAsync(cancellationToken: ct);
            Assert.Equal(1, await fresh.Set<OrderPro.Modules.FieldSales.Domain.SalesLines.SalesLine>().CountAsync(x => x.Code == "LEGACY-FIX", ct));
            await fresh.Database.MigrateAsync(TestContext.Current.CancellationToken);
            Assert.Equal([AppliedMigration, "20261231195245_UnifyFieldSalesInfrastructure"], await ReadHistoryAsync(freshName));
        }
        finally
        {
            await DropDatabaseAsync(freshName);
        }
    }

    private static FieldSalesDbContext CreateContext(string databaseName)
    {
        DbContextOptions<FieldSalesDbContext> options = new DbContextOptionsBuilder<FieldSalesDbContext>()
            .UseSqlServer(ConnectionString(databaseName), sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "fieldsales"))
            .Options;
        return new FieldSalesDbContext(options);
    }

    private static string ConnectionString(string databaseName) => new SqlConnectionStringBuilder
    {
        DataSource = Server,
        InitialCatalog = databaseName,
        IntegratedSecurity = true,
        TrustServerCertificate = true,
        ConnectTimeout = 10
    }.ConnectionString;

    private static async Task<string[]> ReadHistoryAsync(string databaseName)
    {
        await using var connection = new SqlConnection(ConnectionString(databaseName));
        await connection.OpenAsync();
        await using var command = new SqlCommand(
            "SELECT MigrationId FROM [fieldsales].[__EFMigrationsHistory] ORDER BY MigrationId", connection);
        await using SqlDataReader reader = await command.ExecuteReaderAsync();
        var history = new List<string>();
        while (await reader.ReadAsync())
        {
            history.Add(reader.GetString(0));
        }

        return [.. history];
    }

#pragma warning disable CA2100
    private static async Task ExecuteMasterAsync(string sql)
    {
        await using var connection = new SqlConnection(ConnectionString("master"));
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 120 };
        await command.ExecuteNonQueryAsync();
    }
#pragma warning restore CA2100

    private static async Task DropDatabaseAsync(string databaseName)
    {
        await ExecuteMasterAsync($"IF DB_ID(N'{Escape(databaseName)}') IS NOT NULL BEGIN " +
            $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
            $"DROP DATABASE [{databaseName}]; END");
    }

    private static string Escape(string value) => value.Replace("'", "''", StringComparison.Ordinal);
}
