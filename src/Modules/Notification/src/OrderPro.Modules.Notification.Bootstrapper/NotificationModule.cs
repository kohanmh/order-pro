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
        services.AddScoped<INotificationApi, NotificationApi>();
        services.AddScoped<INotificationSendApi, NotificationSendApi>();
        services.AddScoped<INotificationReminderApi>(sp => new NotificationReminderApi(
            sp.GetRequiredService<MediatR.ISender>(),
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Application.Abstractions.Security.NotificationInternalOptions>>().Value));
        services.AddScoped<INotificationSelfFollowupApi, NotificationSelfFollowupApi>();
        services.AddScoped<SelfFollowupEnqueuer>();
        return services;
    }

    public static Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration) =>
        (registration, instanceId) => NotificationInfrastructure.ConfigureConsumers(
            registration, instanceId, NotificationInfrastructure.MessagingOptions(configuration));
}