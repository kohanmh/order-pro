using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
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
    public static Assembly ApplicationAssembly => ModuleAssemblyDiscovery.ApplicationOf<EngagementBootstrapper>();

    public static IServiceCollection AddEngagementModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(ModuleAssemblyDiscovery.PresentationOf<EngagementBootstrapper>());
        services.AddApiVersioningConfiguration();
        services.AddEngagementInfrastructure(configuration);
        services.AddModulePublicApis(ModuleAssemblyDiscovery.ApplicationOf<EngagementBootstrapper>());
        return services;
    }
}