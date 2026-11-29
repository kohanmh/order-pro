using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.IntegrationTests;

public sealed class FieldSalesLocalDbMigrationTests
{
    private const string InitialMigration = "20261121033930_Create Database";
    private const string MappingRetirement = "20261129045619_Create Database";
    private const string Server = @"(localdb)\MSSQLLocalDB";

    [Fact]
    public async Task FreshInstallAndRestoredLegacyDatabaseUpgradePreserveDataAndHistory()
    {
        if (Environment.GetEnvironmentVariable("ORDERPRO_RUN_LOCALDB_MIGRATION_TEST") != "1")
        {
            Assert.Skip("Opt in with ORDERPRO_RUN_LOCALDB_MIGRATION_TEST=1 on a Windows host with SQL Server LocalDB.");
        }

        string suffix = Guid.NewGuid().ToString("N")[..12];
        string freshName = $"OrderPro_FieldSales_Fresh_{suffix}";
        string legacyName = $"OrderPro_FieldSales_Legacy_{suffix}";
        string copyName = $"OrderPro_FieldSales_Copy_{suffix}";
        string backupPath = Path.Combine(Path.GetTempPath(), $"{legacyName}.bak");
        string copyDataPath = Path.Combine(Path.GetTempPath(), $"{copyName}.mdf");
        string copyLogPath = Path.Combine(Path.GetTempPath(), $"{copyName}_log.ldf");

        try
        {
            await using (FieldSalesDbContext fresh = CreateContext(freshName))
            {
                await fresh.Database.MigrateAsync(TestContext.Current.CancellationToken);
                Assert.Equal([InitialMigration, MappingRetirement], await ReadHistoryAsync(freshName));
                await fresh.Database.MigrateAsync(TestContext.Current.CancellationToken);
                Assert.Equal([InitialMigration, MappingRetirement], await ReadHistoryAsync(freshName));
            }

            await using (FieldSalesDbContext legacy = CreateContext(legacyName))
            {
                await legacy.GetService<IMigrator>().MigrateAsync(InitialMigration, TestContext.Current.CancellationToken);
                Assert.Equal([InitialMigration], await ReadHistoryAsync(legacyName));
            }

            Guid sampleId = await InsertSampleAsync(legacyName);
            string[] originalHistory = await ReadHistoryAsync(legacyName);
            string originalSample = await ReadSampleAsync(legacyName, sampleId);
            int originalCount = await CountSalesLinesAsync(legacyName);
            (string dataName, string logName) = await ReadLogicalFileNamesAsync(legacyName);
            await ExecuteMasterAsync($"BACKUP DATABASE [{legacyName}] TO DISK = N'{Escape(backupPath)}' WITH COPY_ONLY, INIT");
            string restoreSql = $"RESTORE DATABASE [{copyName}] FROM DISK = N'{Escape(backupPath)}' WITH REPLACE, " +
                $"MOVE N'{Escape(dataName)}' TO N'{Escape(copyDataPath)}', " +
                $"MOVE N'{Escape(logName)}' TO N'{Escape(copyLogPath)}'";
            await ExecuteMasterAsync(restoreSql);
            Assert.Equal(originalHistory, await ReadHistoryAsync(copyName));
            Assert.Equal(originalSample, await ReadSampleAsync(copyName, sampleId));
            Assert.Equal(originalCount, await CountSalesLinesAsync(copyName));

            await using (FieldSalesDbContext copy = CreateContext(copyName))
            {
                await copy.Database.MigrateAsync(TestContext.Current.CancellationToken);
                Assert.Equal([InitialMigration, MappingRetirement], await ReadHistoryAsync(copyName));
                Assert.Equal(originalSample, await ReadSampleAsync(copyName, sampleId));
                Assert.Equal(originalCount, await CountSalesLinesAsync(copyName));
                await copy.Database.MigrateAsync(TestContext.Current.CancellationToken);
                Assert.Equal([InitialMigration, MappingRetirement], await ReadHistoryAsync(copyName));
                Assert.Equal(originalSample, await ReadSampleAsync(copyName, sampleId));
                Assert.Equal(originalCount, await CountSalesLinesAsync(copyName));
            }

            await ExecuteMasterAsync($"ALTER DATABASE [{copyName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE");
            try
            {
                await ExecuteMasterAsync(restoreSql);
            }
            finally
            {
                await ExecuteMasterAsync($"ALTER DATABASE [{copyName}] SET MULTI_USER");
            }
            Assert.Equal(originalHistory, await ReadHistoryAsync(copyName));
            Assert.Equal(originalSample, await ReadSampleAsync(copyName, sampleId));
            Assert.Equal(originalCount, await CountSalesLinesAsync(copyName));
        }
        finally
        {
            await DropDatabaseAsync(copyName);
            await DropDatabaseAsync(legacyName);
            await DropDatabaseAsync(freshName);
            if (File.Exists(backupPath))
            {
                File.Delete(backupPath);
            }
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

    private static async Task<Guid> InsertSampleAsync(string databaseName)
    {
        await using var connection = new SqlConnection(ConnectionString(databaseName));
        await connection.OpenAsync();
        await using var command = new SqlCommand(
            "INSERT INTO [fieldsales].[SalesLines] " +
            "(Id, Name, Code, IsActive, CreatedAtUtc, UpdatedAtUtc) " +
            "OUTPUT INSERTED.Id VALUES (NEWID(), N'Migration sample', N'MIG-1', 1, SYSUTCDATETIME(), SYSUTCDATETIME())",
            connection);
        return (Guid)(await command.ExecuteScalarAsync() ?? throw new InvalidOperationException("Sample insert failed."));
    }

    private static async Task<string> ReadSampleAsync(string databaseName, Guid id)
    {
        await using var connection = new SqlConnection(ConnectionString(databaseName));
        await connection.OpenAsync();
        await using var command = new SqlCommand(
            "SELECT CONCAT(CONVERT(nvarchar(36), Id), N'|', Name, N'|', Code, N'|', CONVERT(nvarchar(1), IsActive)) " +
            "FROM [fieldsales].[SalesLines] WHERE Id = @id", connection);
        command.Parameters.AddWithValue("@id", id);
        return (string)(await command.ExecuteScalarAsync() ?? throw new InvalidOperationException("Sample row is missing."));
    }

    private static async Task<int> CountSalesLinesAsync(string databaseName)
    {
        await using var connection = new SqlConnection(ConnectionString(databaseName));
        await connection.OpenAsync();
        await using var command = new SqlCommand("SELECT COUNT(*) FROM [fieldsales].[SalesLines]", connection);
        return (int)(await command.ExecuteScalarAsync() ?? throw new InvalidOperationException("Count query failed."));
    }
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

    private static async Task<(string Data, string Log)> ReadLogicalFileNamesAsync(string databaseName)
    {
        await using var connection = new SqlConnection(ConnectionString("master"));
        await connection.OpenAsync();
        await using var command = new SqlCommand(
            "SELECT name, type_desc FROM sys.master_files WHERE database_id = DB_ID(@database)", connection);
        command.Parameters.AddWithValue("@database", databaseName);
        await using SqlDataReader reader = await command.ExecuteReaderAsync();
        string? data = null;
        string? log = null;
        while (await reader.ReadAsync())
        {
            if (reader.GetString(1) == "ROWS")
            {
                data = reader.GetString(0);
            }
            if (reader.GetString(1) == "LOG")
            {
                log = reader.GetString(0);
            }
        }
        return (data ?? throw new InvalidOperationException("Data file not found."),
            log ?? throw new InvalidOperationException("Log file not found."));
    }

    // SQL is assembled only from test-generated database names and escaped local paths.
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
