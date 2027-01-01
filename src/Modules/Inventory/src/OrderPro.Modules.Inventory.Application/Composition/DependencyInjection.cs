using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Inventory.Application.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Inventory.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddInventoryApplication(this IServiceCollection services)
    {
        services.AddScoped<IInventoryAvailabilityApi, InventoryApi>();
        services.AddScoped<InventoryReadApi>();
        services.AddScoped<IInventoryAssistantApi>(provider => provider.GetRequiredService<InventoryReadApi>());
        services.AddScoped<IInventoryIntelligenceApi>(provider => provider.GetRequiredService<InventoryReadApi>());
        services.AddScoped<IStoreSellableInventoryApi, StoreSellableInventoryApi>();
        services.AddScoped<OrderPro.Modules.Inventory.Application.Stocks.Queries.Shared.SellableStockRequestCache>();
        return services;
    }
}
