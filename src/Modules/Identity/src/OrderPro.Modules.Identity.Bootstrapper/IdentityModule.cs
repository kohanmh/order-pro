using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using MassTransit;
using System.Reflection;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.PushSubscriptions.PublicApi;
using OrderPro.Modules.Identity.Application.Users.PublicApi;
using OrderPro.Modules.Identity.Application.Settings.PublicApi;
using OrderPro.Modules.Identity.Infrastructure;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Identity.PublicApi.Notifications;

namespace OrderPro.Modules.Identity.Bootstrapper;

public static class IdentityModule
{
    public static Assembly ApplicationAssembly => ModuleAssemblyDiscovery.ApplicationOf<IdentityBootstrapper>();

    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(ModuleAssemblyDiscovery.PresentationOf<IdentityBootstrapper>());
        services.AddApiVersioningConfiguration();
        services.AddIdentityInfrastructure(configuration);
        services.AddModulePublicApis(ModuleAssemblyDiscovery.ApplicationOf<IdentityBootstrapper>());
        services.AddModulePublicApis(System.Reflection.Assembly.GetExecutingAssembly());
        return services;
    }
    public static Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration) =>
        (registration, instanceId) => IdentityInfrastructure.ConfigureConsumers(registration, instanceId, IdentityInfrastructure.GetMessagingOptions(configuration));
}
