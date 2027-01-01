using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.Modules.DataImport.Bootstrapper;

public sealed class DataImportBootstrapper : IModuleBootstrapper
{
    public string Name => "dataImport";
    public int Order => 140;
    public Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public void RegisterServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddDataImportModule(configuration);


}