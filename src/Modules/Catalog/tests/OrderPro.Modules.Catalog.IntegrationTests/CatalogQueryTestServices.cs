using OrderPro.Modules.Catalog.Bootstrapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Infrastructure;

namespace OrderPro.Modules.Catalog.IntegrationTests;

internal static class CatalogQueryTestServices
{
    internal static ServiceProvider Create(IDbConnectionFactory connections, string connectionString)
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = connectionString,
            ["Catalog:Ordering:BaseUrl"] = "http://127.0.0.1:1/"
        };
        return new ServiceCollection()
            .AddLogging()
            .AddScoped(_ => connections)
            .AddCatalogModule(configuration)
            .BuildServiceProvider();
    }
}
