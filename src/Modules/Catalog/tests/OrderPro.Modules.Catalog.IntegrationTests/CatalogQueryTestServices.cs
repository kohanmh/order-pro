using OrderPro.Modules.Catalog.Bootstrapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Infrastructure;

namespace OrderPro.Modules.Catalog.IntegrationTests;

internal static class CatalogQueryTestServices
{
    internal static string ReadPlaceholder(string writeConnectionString)
    {
        var write = new SqlConnectionStringBuilder(writeConnectionString);
        return new SqlConnectionStringBuilder
        {
            DataSource = "unused",
            InitialCatalog = write.InitialCatalog,
            UserID = "catalog_fixture_read",
            Password = "unused"
        }.ConnectionString;
    }

    internal static ServiceProvider Create(IDbConnectionFactory connections, string connectionString)
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = connectionString,
            ["ConnectionStrings:ReadDatabase"] = ReadPlaceholder(connectionString),
            ["Catalog:Ordering:BaseUrl"] = "http://127.0.0.1:1/"
        };
        return new ServiceCollection()
            .AddLogging()

            .AddCatalogModule(configuration)
            .AddKeyedScoped<IDbConnectionFactory>(typeof(CatalogQueryModule), (_, _) => connections)
            .BuildServiceProvider();
    }
}
