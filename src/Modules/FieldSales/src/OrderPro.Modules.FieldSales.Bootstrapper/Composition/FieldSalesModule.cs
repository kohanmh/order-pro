using OrderPro.Modules.FieldSales.Application.Visits.PublicApi;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.FieldSales.Application.Visitors.PublicApi;
using OrderPro.Modules.FieldSales.Infrastructure;
using OrderPro.Modules.FieldSales.PublicApi;

namespace OrderPro.Modules.FieldSales.Bootstrapper;

public static class FieldSalesModule
{
    public static Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public static IServiceCollection AddFieldSalesModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddFieldSalesInfrastructure(configuration);
        services.AddScoped<IFieldSalesApi, FieldSalesApi>();
        services.AddScoped<IFieldSalesVisitApi, FieldSalesVisitApi>();
        return services;
    }
}
