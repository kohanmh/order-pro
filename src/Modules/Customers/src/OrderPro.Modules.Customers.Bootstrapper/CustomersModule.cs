using OrderPro.BuildingBlocks.Infrastructure.Composition;
using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Application;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Customers.Presentation;

namespace OrderPro.Modules.Customers.Bootstrapper;

public static class CustomersModule
{
    public static Assembly ApplicationAssembly => ModuleAssemblyDiscovery.ApplicationOf<CustomersBootstrapper>();

    public static IServiceCollection AddCustomersModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddCustomersApplication();
        services.AddCustomersInfrastructure(configuration);
        services.AddCustomersPresentation(ModuleAssemblyDiscovery.PresentationOf<CustomersBootstrapper>());
        services.AddCustomersInboxHandlers(configuration);

        return services;
    }

    public static Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration)
    {
        ModuleMessagingOptions options = Infrastructure.DependencyInjection.GetCustomersMessagingOptions(configuration);
        return (registration, instanceId) => Infrastructure.DependencyInjection.ConfigureCustomersConsumers(registration, instanceId, options);
    }
}
