using OrderPro.Modules.Engagement.Application.Discounts.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Engagement.Infrastructure;

namespace OrderPro.Modules.Engagement.Bootstrapper;

public static class EngagementModule
{
    public static Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public static IServiceCollection AddEngagementModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddEngagementInfrastructure(configuration);
        services.AddScoped<IEngagementPricingApi, EngagementPricingApi>();
        services.AddScoped<IEngagementReservationApi, EngagementReservationApi>();
        return services;
    }
}