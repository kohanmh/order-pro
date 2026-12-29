using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.SalesAi.Application.Offers;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;
using OrderPro.Modules.SalesAi.Application.Abstractions.Marketing;
using OrderPro.Modules.SalesAi.Application.Abstractions.Notification;
using OrderPro.Modules.SalesAi.Application.Abstractions.Ordering;
using OrderPro.Modules.SalesAi.Domain;
using OrderPro.Modules.SalesAi.Infrastructure.Database;
using OrderPro.Modules.SalesAi.Infrastructure.Http;
using OrderPro.Modules.SalesAi.Infrastructure.SalesAi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace OrderPro.Modules.SalesAi.Infrastructure;

public static class SalesAiModule
{
    public static IServiceCollection AddSalesAiModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddDbContext<SalesAiDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("WriteDatabase")!,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.SalesAi)));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<SalesAiDbContext>());
        services.AddScoped<ISalesAiRepository, SalesAiRepository>();
        services.AddScoped<StoreProductPurchasability>();
        services.AddHttpContextAccessor();
        services.AddTransient<AuthTokenHandler>();
        AddNamedClient<ICatalogProductClient, CatalogProductClient>(services, configuration, "SalesAi:Catalog:BaseUrl", "SalesAi.Catalog");
        AddNamedClient<ICustomerDirectoryClient, CustomerDirectoryClient>(services, configuration, "SalesAi:Customers:BaseUrl", "SalesAi.Customers");
        AddNamedClient<IUserDirectoryClient, UserDirectoryClient>(services, configuration, "SalesAi:Identity:BaseUrl", "SalesAi.Identity");
        AddNamedClient<ISalesCartClient, SalesCartClient>(services, configuration, "SalesAi:Ordering:BaseUrl", "SalesAi.Ordering");
        AddNamedClient<IMarketingGateClient, MarketingGateClient>(services, configuration, "SalesAi:MarketingIntel:BaseUrl", "SalesAi.MarketingIntel");
        AddNamedClient<IVisitSmsClient, VisitSmsClient>(services, configuration, "SalesAi:Notification:BaseUrl", "SalesAi.Notification");
        return services;
    }

    private static void AddNamedClient<TClient, TImplementation>(
        IServiceCollection services,
        IConfiguration configuration,
        string configurationKey,
        string name)
        where TClient : class
        where TImplementation : class, TClient
    {
        Uri baseAddress = configuration.GetValue<Uri>(configurationKey)
            ?? throw new InvalidOperationException($"{configurationKey} must be an absolute URI.");
        if (!baseAddress.IsAbsoluteUri)
        {
            throw new InvalidOperationException($"{configurationKey} must be an absolute URI.");
        }

        services.AddHttpClient<TClient, TImplementation>(name, client =>
        {
            client.BaseAddress = baseAddress;
            client.Timeout = TimeSpan.FromSeconds(8);
        }).AddHttpMessageHandler<AuthTokenHandler>();
    }
}
