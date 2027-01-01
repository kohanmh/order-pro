using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.Modules.FieldSales.Bootstrapper;

public sealed class FieldSalesBootstrapper : IModuleBootstrapper
{
    public string Name => "fieldsales";
    public int Order => 80;
    public Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public void RegisterServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddFieldSalesModule(configuration);


}