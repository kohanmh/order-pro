using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.Modules.MarketingIntel.Bootstrapper;

public sealed class MarketingIntelBootstrapper : IModuleBootstrapper
{
    public string Name => "marketingintel";
    public int Order => 110;
    public Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public void RegisterServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddMarketingIntelModule(configuration);


}