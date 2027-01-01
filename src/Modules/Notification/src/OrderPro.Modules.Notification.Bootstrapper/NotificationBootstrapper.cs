using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.Modules.Notification.Bootstrapper;

public sealed class NotificationBootstrapper : IModuleBootstrapper
{
    public string Name => "notification";
    public int Order => 100;
    public Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public void RegisterServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddNotificationModule(configuration);

    public int? ConsumerOrder => 70;

    public Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration, string redisConnectionString) =>
        NotificationModule.ConfigureConsumers(configuration);
}