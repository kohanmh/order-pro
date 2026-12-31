using OrderPro.Modules.MarketingIntel.Infrastructure.PublicApi;
using OrderPro.Modules.MarketingIntel.PublicApi.Segments;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.MarketingIntel.Application.Deliveries.PublicApi;
using OrderPro.Modules.MarketingIntel.PublicApi.Deliveries;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Webhooks;
using OrderPro.Modules.MarketingIntel.Infrastructure.Webhooks;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;
using OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;
using OrderPro.Modules.MarketingIntel.Infrastructure.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;

namespace OrderPro.Modules.MarketingIntel.Infrastructure;

public static class MarketingIntelModule
{
    public static IServiceCollection AddMarketingIntelModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.Configure<MarketingIntelOptions>(configuration.GetSection(MarketingIntelOptions.SectionName));
        services.AddScoped<IMarketingDeliveryApi>(sp => new MarketingDeliveryApi(
            sp.GetRequiredService<MediatR.ISender>(),
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<MarketingIntelOptions>>().Value));
        services.AddHttpContextAccessor();
        services.AddScoped<IMarketingSegmentAudienceApi, MarketingSegmentAudienceApi>();
        AddNamedClient<IOrderStatsClient, HttpOrderStatsClient>(
            services,
            configuration,
            "MarketingIntel.Ordering",
            "MarketingIntel:Ordering:BaseUrl");
        services.AddScoped<IInventoryStockClient, InventoryPublicApiStockClient>();
        services.AddScoped<IRuntimeSettingsClient, LegacyAnonymousRuntimeSettingsClient>();
        services.AddScoped<IUserDirectoryClient, IdentityUserDirectoryClient>();
        AddNamedClient<IHostDirectory, HttpHostDirectory>(
            services,
            configuration,
            "MarketingIntel.Host",
            "MarketingIntel:Host:BaseUrl");
        services.AddDbContext<MarketingIntelDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("WriteDatabase")!,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.MarketingIntel)));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<MarketingIntelDbContext>());
        services.AddHttpClient("MarketingIntel.Webhooks", httpClient =>
        {
            httpClient.Timeout = TimeSpan.FromSeconds(5);
        });
        services.AddScoped<IOutboundWebhookDispatcher, OutboundWebhookDispatcher>();
        services.AddScoped<IMarketingIntelRepository, MarketingIntelRepository>();
        return services;
    }

    private static void AddNamedClient<TClient, TImplementation>(
        IServiceCollection services,
        IConfiguration configuration,
        string name,
        string key)
        where TClient : class
        where TImplementation : class, TClient
    {
        string? configured = configuration[key];
        if (string.IsNullOrWhiteSpace(configured))
        {
            configured = "http://localhost:5000/";
        }

        if (!Uri.TryCreate(configured, UriKind.Absolute, out Uri? baseAddress))
        {
            baseAddress = new Uri("http://localhost:5000/", UriKind.Absolute);
        }

        string absolute = baseAddress.AbsoluteUri;
        if (!absolute.EndsWith('/'))
        {
            absolute += "/";
        }

        services.AddHttpClient<TClient, TImplementation>(name, httpClient =>
        {
            httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
            httpClient.Timeout = TimeSpan.FromSeconds(10);
        });
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context MarketingIntelDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context MarketingIntelDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj