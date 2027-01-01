using OrderPro.BuildingBlocks.Application.Composition;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Application.PublicApi;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Customers.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCustomersApplication(this IServiceCollection services)
    {
        services.AddModulePublicApis(System.Reflection.Assembly.GetExecutingAssembly());

        return services;
    }
}
