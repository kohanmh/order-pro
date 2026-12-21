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
    public static Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public static IServiceCollection AddCustomersModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddCustomersApplication();
        services.AddCustomersInfrastructure(configuration);
        services.AddCustomersPresentation();
        services.AddCustomersInboxHandlers(Presentation.AssemblyReference.Assembly, configuration);

        return services;
    }

    public static Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration)
    {
        bool useConsumerOutbox = configuration.GetValue<bool>(Infrastructure.DependencyInjection.ConsumerOutboxEnabledKey);
        bool useUnifiedMessaging = configuration.GetValue<bool>(Infrastructure.DependencyInjection.UnifiedMessagingEnabledKey);
        ModuleMessagingOptions? options = useUnifiedMessaging
            ? configuration.GetSection("Customers:Messaging:Unified").Get<ModuleMessagingOptions>() : null;
        return (registration, instanceId) =>
            Infrastructure.DependencyInjection.ConfigureCustomersConsumers(registration, instanceId, useConsumerOutbox, useUnifiedMessaging, options);
    }
}
