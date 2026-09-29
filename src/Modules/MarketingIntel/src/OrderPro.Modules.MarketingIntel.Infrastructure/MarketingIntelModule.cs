using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Webhooks;
using OrderPro.Modules.MarketingIntel.Infrastructure.Webhooks;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;
using OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;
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
        services.AddDbContext<MarketingIntelDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("Database")!,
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
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context MarketingIntelDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context MarketingIntelDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj