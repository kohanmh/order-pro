using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.Modules.Assistant.Bootstrapper;

public sealed class AssistantBootstrapper : IModuleBootstrapper
{
    public string Name => "assistant";
    public int Order => 120;

    public void RegisterServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddAssistantModule(configuration);


}