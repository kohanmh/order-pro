using OrderPro.BuildingBlocks.Application.Composition;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Inventory.Application.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Inventory.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddInventoryApplication(this IServiceCollection services)
    {
        services.AddModulePublicApis(System.Reflection.Assembly.GetExecutingAssembly());
        services.AddScoped<OrderPro.Modules.Inventory.Application.Stocks.Queries.Shared.SellableStockRequestCache>();
        return services;
    }
}
