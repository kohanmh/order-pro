using Dapper;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Catalog.Infrastructure.Database;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Bootstrapper;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Infrastructure;

namespace OrderPro.Modules.Catalog.IntegrationTests;

public sealed class CatalogConnectionPolicySqlTests
{
    [Fact]
    public async Task Configured_read_login_can_query_but_cannot_write_and_unit_of_work_uses_the_writer()
    {
        string? read = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_POLICY_READ_TEST_SQL");
        string? write = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_POLICY_WRITE_TEST_SQL");
        if (string.IsNullOrWhiteSpace(read) || string.IsNullOrWhiteSpace(write))
        {
            await Isolated_sql_server_read_principal_cannot_mutate_and_writer_can();
            return;
        }

        await VerifyPrincipalsAsync(read, write);
    }

    private static async Task Isolated_sql_server_read_principal_cannot_mutate_and_writer_can()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_POLICY_ADMIN_TEST_SQL");
        if (string.IsNullOrWhiteSpace(configured))
        {
            Assert.Skip("Use a disposable local SQL Server instance for Catalog principal verification.");
        }

        var admin = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
        Assert.StartsWith("127.0.0.1,", admin.DataSource, StringComparison.Ordinal);
        string suffix = Guid.NewGuid().ToString("N");
        string database = $"OrderProCatalogPolicy_{suffix}";
        string reader = $"catalog_read_{suffix}";
        string writer = $"catalog_write_{suffix}";
        string password = $"Fixture!{Guid.NewGuid():N}Z9";
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var master = new SqlConnection(admin.ConnectionString);
        await master.OpenAsync(ct);
        var migration = new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = database };
        try
        {
            DbContextOptions<CatalogDbContext> options = new DbContextOptionsBuilder<CatalogDbContext>()
                .UseSqlServer(migration.ConnectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "catalog"))
                .Options;
            await using (var context = new CatalogDbContext(options))
            {
                await context.Database.MigrateAsync(ct);
            }

            await master.ExecuteAsync(new CommandDefinition(
                $"CREATE LOGIN [{reader}] WITH PASSWORD=N'{password}'; CREATE LOGIN [{writer}] WITH PASSWORD=N'{password}';",
                cancellationToken: ct));
            await using (var catalog = new SqlConnection(migration.ConnectionString))
            {
                await catalog.ExecuteAsync(new CommandDefinition(
                    $"CREATE USER [{reader}] FOR LOGIN [{reader}]; GRANT SELECT ON SCHEMA::catalog TO [{reader}]; " +
                    $"DENY INSERT, UPDATE, DELETE ON SCHEMA::catalog TO [{reader}]; " +
                    $"CREATE USER [{writer}] FOR LOGIN [{writer}]; GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::catalog TO [{writer}];",
                    cancellationToken: ct));
            }

            var read = new SqlConnectionStringBuilder(migration.ConnectionString) { UserID = reader, Password = password };
            var write = new SqlConnectionStringBuilder(migration.ConnectionString) { UserID = writer, Password = password };
            await VerifyPrincipalsAsync(read.ConnectionString, write.ConnectionString);
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await master.ExecuteAsync(new CommandDefinition(
                $"IF DB_ID(N'{database}') IS NOT NULL BEGIN ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]; END; " +
                $"IF SUSER_ID(N'{reader}') IS NOT NULL DROP LOGIN [{reader}]; IF SUSER_ID(N'{writer}') IS NOT NULL DROP LOGIN [{writer}];",
                cancellationToken: CancellationToken.None));
        }
    }
    private static async Task VerifyPrincipalsAsync(string read, string write)
    {
        Assert.StartsWith("OrderProCatalogPolicy_", new SqlConnectionStringBuilder(write).InitialCatalog, StringComparison.Ordinal);
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = read,
            ["ConnectionStrings:WriteDatabase"] = write
        };
        await using ServiceProvider provider = new ServiceCollection().AddLogging()
            .AddCatalogModule(configuration).BuildServiceProvider();
        CancellationToken ct = TestContext.Current.CancellationToken;
        var brand = Brand.Create("Policy fixture", "policy-fixture", DateTime.UnixEpoch);
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<IBrandCommandRepository>().Add(brand);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
        }

        await using AsyncServiceScope readScope = provider.CreateAsyncScope();
        IDapperQueryExecutor<CatalogQueryModule> executor =
            readScope.ServiceProvider.GetRequiredService<IDapperQueryExecutor<CatalogQueryModule>>();
        Assert.Equal(brand.Id, await executor.QuerySingleAsync<Guid>(QueryConsistency.Eventual,
            "catalog.ConnectionPolicy", "SELECT Id FROM catalog.Brands WHERE Id = @Id;", new { brand.Id }, ct));

        IDbConnectionFactory connections = readScope.ServiceProvider.GetRequiredKeyedService<IDbConnectionFactory>(typeof(CatalogQueryModule));
        await using System.Data.Common.DbConnection connection = await connections.OpenConnectionAsync(ct);
        foreach (string sql in new[]
        {
            "INSERT INTO catalog.Brands (Id, Name) VALUES (NEWID(), N'denied');",
            "UPDATE catalog.Brands SET Name = N'denied' WHERE Id = @Id;",
            "DELETE FROM catalog.Brands WHERE Id = @Id;"
        })
        {
            SqlException denied = await Assert.ThrowsAsync<SqlException>(() =>
                connection.ExecuteAsync(new CommandDefinition(sql, new { brand.Id }, cancellationToken: ct)));
            Assert.Equal(229, denied.Number);
        }

        Assert.Equal("Policy fixture", await executor.QuerySingleAsync<string>(QueryConsistency.Eventual,
            "catalog.ConnectionPolicy", "SELECT Name FROM catalog.Brands WHERE Id = @Id;", new { brand.Id }, ct));
    }
}
