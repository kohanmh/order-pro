using OrderPro.BuildingBlocks.Infrastructure.Composition;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Assistant.Infrastructure;

namespace OrderPro.Modules.Assistant.Bootstrapper;

public static class AssistantModule
{
    public static IServiceCollection AddAssistantModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAssistantInfrastructure(configuration);
        services.AddEndpoints(ModuleAssemblyDiscovery.PresentationOf<AssistantBootstrapper>());
        services.AddApiVersioningConfiguration();
        return services;
    }
}