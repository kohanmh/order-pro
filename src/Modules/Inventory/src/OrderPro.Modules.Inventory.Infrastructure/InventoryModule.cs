using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.RouteReturns;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;
using OrderPro.Modules.Inventory.Application.Abstractions.Pricing;
using OrderPro.Modules.Inventory.Infrastructure.Http;
using OrderPro.Modules.Inventory.Infrastructure.Inventory;
using OrderPro.Modules.Inventory.Infrastructure.Warehouses;

namespace OrderPro.Modules.Inventory.Infrastructure;

public static class InventoryModule
{
    public static IServiceCollection AddInventoryModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddInfrastructure(configuration);

        return services;
    }

    private static void AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        string databaseConnectionString = configuration.GetConnectionString("Database")!;

        services.AddDbContext<InventoryDbContext>(options =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Inventory)));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<InventoryDbContext>());

        services.AddScoped<IWarehouseRepository, WarehouseRepository>();
        services.AddScoped<IStockRepository, StockRepository>();
        services.AddScoped<IStockMovementRepository, StockMovementRepository>();
        services.AddScoped<IStockReservationRepository, StockReservationRepository>();
        services.AddScoped<IStockReservationLotAllocationRepository, StockReservationLotAllocationRepository>();
        services.AddScoped<IInventoryLotRepository, InventoryLotRepository>();
        services.AddScoped<IPurchaseReceiptRepository, PurchaseReceiptRepository>();
        services.AddScoped<IStockTransferRepository, StockTransferRepository>();
        services.AddScoped<ICycleCountRepository, CycleCountRepository>();
        services.AddScoped<IInventoryOperationRepository, InventoryOperationRepository>();
        services.AddScoped<IRouteReturnReceiptRepository, RouteReturnReceiptRepository>();
        services.AddScoped<OrderPro.Modules.Inventory.Application.Transfers.StockTransferWorkflow>();

        services.AddHttpContextAccessor();
        services.AddTransient<AuthTokenHandler>();

        Uri catalogBaseAddress = configuration.GetValue<Uri>("Inventory:Catalog:BaseUrl")
            ?? throw new InvalidOperationException("Inventory:Catalog:BaseUrl is required.");
        if (!catalogBaseAddress.IsAbsoluteUri)
        {
            throw new InvalidOperationException("Inventory:Catalog:BaseUrl must be an absolute URI.");
        }

        services.AddHttpClient<ICatalogClient, CatalogClient>("Inventory.Catalog", client =>
        {
            client.BaseAddress = catalogBaseAddress;
            client.Timeout = TimeSpan.FromSeconds(5);
        }).AddHttpMessageHandler<AuthTokenHandler>();

        Uri pricingBaseAddress = configuration.GetValue<Uri>("Inventory:Pricing:BaseUrl")
            ?? throw new InvalidOperationException("Inventory:Pricing:BaseUrl is required.");
        if (!pricingBaseAddress.IsAbsoluteUri)
        {
            throw new InvalidOperationException("Inventory:Pricing:BaseUrl must be an absolute URI.");
        }

        services.AddHttpClient<IVendorBranchLookupClient, VendorBranchLookupClient>(
            "Inventory.Pricing.VendorBranches",
            client =>
            {
                client.BaseAddress = pricingBaseAddress;
                client.Timeout = TimeSpan.FromSeconds(5);
            }).AddHttpMessageHandler<AuthTokenHandler>();
    }
}
