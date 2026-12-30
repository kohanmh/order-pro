using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Pricing.Infrastructure;
using OrderPro.Modules.Pricing.Bootstrapper;

namespace OrderPro.Modules.Pricing.IntegrationTests;

internal static class PricingQueryTestServices
{
    internal static ServiceProvider Create(IDbConnectionFactory connections, string? write = null, OrderPro.BuildingBlocks.Application.Clock.IDateTimeProvider? clock = null)
    {
        string writeConnection = write ?? "Server=unused;Database=PricingTest;Integrated Security=true;TrustServerCertificate=True";
        var builder = new SqlConnectionStringBuilder(writeConnection);
        string readConnection = new SqlConnectionStringBuilder { DataSource = "unused", InitialCatalog = builder.InitialCatalog,
            UserID = "pricing_fixture_reader", Password = "unused" }.ConnectionString;
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = writeConnection,
            ["ConnectionStrings:ReadDatabase"] = readConnection
        };
        IServiceCollection services = new ServiceCollection().AddLogging().AddPricingModule(configuration);
        if (clock is not null)
        {
            services.AddSingleton(clock);
        }
        return services
            .AddKeyedScoped<IDbConnectionFactory>(typeof(PricingQueryModule), (_, _) => connections)
            .BuildServiceProvider();
    }
}
