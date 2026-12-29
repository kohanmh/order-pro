using Dapper;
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
            Assert.Skip("Use dedicated Catalog SQL test credentials.");
        }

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
            scope.ServiceProvider.GetRequiredService<IBrandRepository>().Insert(brand);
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
