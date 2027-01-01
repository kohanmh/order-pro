using OrderPro.BuildingBlocks.Infrastructure.Composition;
using System.Reflection;
using OrderPro.Modules.Pricing.Application;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Pricing.Infrastructure;

namespace OrderPro.Modules.Pricing.Bootstrapper;

public static class PricingModule
{
    public static Assembly ApplicationAssembly => ModuleAssemblyDiscovery.ApplicationOf<PricingBootstrapper>();

    public static IServiceCollection AddPricingModule(this IServiceCollection services, IConfiguration configuration)
    {
        Assembly presentation = ModuleAssemblyDiscovery.PresentationOf<PricingBootstrapper>();
        services.AddEndpoints(presentation);
        services.AddApiVersioningConfiguration();
        services.AddPricingApplication();
        services.AddPricingInfrastructure(configuration);
        return services;
    }

    public static Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration)
    {
        ModuleMessagingOptions options = PricingInfrastructure.GetPricingMessagingOptions(configuration);
        return (registration, instanceId) => PricingInfrastructure.ConfigureConsumers(registration, instanceId, options);
    }
}
