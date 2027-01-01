using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Finance.Infrastructure;
using OrderPro.Modules.Finance.Application.FinancePortal.PublicApi;
using OrderPro.Modules.Finance.PublicApi;

namespace OrderPro.Modules.Finance.Bootstrapper;

public static class FinanceModule
{
    public static Assembly ApplicationAssembly => ModuleAssemblyDiscovery.ApplicationOf<FinanceBootstrapper>();

    public static IServiceCollection AddFinanceModule(this IServiceCollection services, IConfiguration configuration)
    {
        Assembly presentation = ModuleAssemblyDiscovery.PresentationOf<FinanceBootstrapper>();
        services.AddEndpoints(presentation);
        services.AddApiVersioningConfiguration();
        services.AddFinanceInfrastructure(configuration);
        services.AddModulePublicApis(ModuleAssemblyDiscovery.ApplicationOf<FinanceBootstrapper>());
        return services;
    }

    public static Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration) =>
        (registration, instanceId) => FinanceInfrastructure.ConfigureConsumers(registration, instanceId, FinanceInfrastructure.GetMessagingOptions(configuration));
}
