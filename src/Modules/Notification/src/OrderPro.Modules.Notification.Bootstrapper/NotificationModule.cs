using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Notification.Application.PublicApi;
using OrderPro.Modules.Notification.Infrastructure;
using OrderPro.Modules.Notification.PublicApi;

namespace OrderPro.Modules.Notification.Bootstrapper;

public static class NotificationModule
{
    public static Assembly ApplicationAssembly => ModuleAssemblyDiscovery.ApplicationOf<NotificationBootstrapper>();

    public static IServiceCollection AddNotificationModule(this IServiceCollection services, IConfiguration configuration)
    {
        Assembly presentation = ModuleAssemblyDiscovery.PresentationOf<NotificationBootstrapper>();
        services.AddEndpoints(presentation);
        services.AddApiVersioningConfiguration();
        services.AddNotificationInfrastructure(configuration);
        services.AddModulePublicApis(ModuleAssemblyDiscovery.ApplicationOf<NotificationBootstrapper>());
        services.AddModulePublicApis(System.Reflection.Assembly.GetExecutingAssembly());
        services.AddScoped<SelfFollowupEnqueuer>();
        return services;
    }

    public static Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration) =>
        (registration, instanceId) => NotificationInfrastructure.ConfigureConsumers(
            registration, instanceId, NotificationInfrastructure.MessagingOptions(configuration));
}