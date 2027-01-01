using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.Modules.Finance.Bootstrapper;

public sealed class FinanceBootstrapper : IModuleBootstrapper
{
    public string Name => "finance";
    public int Order => 70;
    public Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public void RegisterServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddFinanceModule(configuration);

    public int? ConsumerOrder => 60;

    public Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration, string redisConnectionString) =>
        FinanceModule.ConfigureConsumers(configuration);
}