using System.Reflection;
using OrderPro.Modules.Inventory.Application;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Inventory.Infrastructure;

namespace OrderPro.Modules.Inventory.Bootstrapper;

public static class InventoryModule
{
    public static Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public static IServiceCollection AddInventoryModule(this IServiceCollection services, IConfiguration configuration)
    {
        Assembly presentation = Presentation.AssemblyReference.Assembly;
        services.AddEndpoints(presentation);
        services.AddApiVersioningConfiguration();
        services.AddInventoryApplication();
        services.AddInventoryInfrastructure(configuration, presentation);
        return services;
    }

    public static Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration)
    {
        ModuleMessagingOptions options = InventoryInfrastructure.GetInventoryMessagingOptions(configuration);
        return (registration, instanceId) => InventoryInfrastructure.ConfigureConsumers(registration, instanceId, options, Presentation.AssemblyReference.Assembly);
    }
}
