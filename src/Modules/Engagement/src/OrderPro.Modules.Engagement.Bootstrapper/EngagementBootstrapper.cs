using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.Modules.Engagement.Bootstrapper;

public sealed class EngagementBootstrapper : IModuleBootstrapper
{
    public string Name => "engagement";
    public int Order => 90;
    public Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public void RegisterServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddEngagementModule(configuration);


}