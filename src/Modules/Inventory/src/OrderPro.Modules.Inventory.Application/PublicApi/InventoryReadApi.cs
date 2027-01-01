using OrderPro.BuildingBlocks.Application.Composition;
using MediatR;
using OrderPro.Modules.Inventory.Application.Abstractions.Identity;
using OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantIncoming;
using OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantProductAvailability;
using OrderPro.Modules.Inventory.Application.Intelligence.Queries.GetIntelligenceStocks;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductsAvailability;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Inventory.Application.PublicApi;

[ModulePublicApi(typeof(InventoryReadApi))]
[ModulePublicApi(typeof(IInventoryAssistantApi), typeof(InventoryReadApi))]
[ModulePublicApi(typeof(IInventoryIntelligenceApi), typeof(InventoryReadApi))]
internal sealed class InventoryReadApi(ISender sender, IInventoryCaller caller) : IInventoryAssistantApi, IInventoryIntelligenceApi
{
    private static readonly Error Denied = Error.Forbidden("Inventory.AccessDenied", "Inventory permission is required.");

    public async Task<Result<InventoryAssistantIncoming>> GetCustomerIncomingAsync(Guid? productId, CancellationToken cancellationToken)
    {
        if (!await caller.IsAuthorizedAsync("customer-catalog:read"))
        {
            return Result.Failure<InventoryAssistantIncoming>(Denied);
        }
        Result<AssistantIncomingResponse> result = await sender.Send(new GetAssistantIncomingQuery(productId), cancellationToken);
        return result.IsFailure ? Result.Failure<InventoryAssistantIncoming>(result.Error) : new InventoryAssistantIncoming(
            [.. result.Value.Items.Select(item => new InventoryAssistantIncomingItem(item.ProductId, item.Quantity, item.ExpectedAtUtc))], result.Value.AsOfUtc);
    }

    public async Task<Result<IReadOnlyList<InventoryCustomerAvailability>>> GetCustomerAvailabilityAsync(Guid storeId, Guid? vendorBranchId,
        IReadOnlyList<Guid> productIds, CancellationToken cancellationToken)
    {
        if (!await caller.IsAuthorizedAsync("customer-catalog:read"))
        {
            return Result.Failure<IReadOnlyList<InventoryCustomerAvailability>>(Denied);
        }
        Result<IReadOnlyList<StoreProductAvailabilityResponse>> result = await sender.Send(new GetStoreProductsAvailabilityQuery(storeId, productIds, vendorBranchId), cancellationToken);
        return result.IsFailure ? Result.Failure<IReadOnlyList<InventoryCustomerAvailability>>(result.Error)
            : Result.Success<IReadOnlyList<InventoryCustomerAvailability>>([.. result.Value.Select(item => new InventoryCustomerAvailability(item.ProductId, item.StoreId, Math.Max(0, item.Available), item.WarehouseCount))]);
    }

    public async Task<Result<InventoryAssistantAvailability>> GetAdminAvailabilityAsync(Guid productId, CancellationToken cancellationToken)
    {
        if (!await caller.IsAuthorizedAsync("warehouses:read"))
        {
            return Result.Failure<InventoryAssistantAvailability>(Denied);
        }
        Result<AssistantAvailabilityResponse> result = await sender.Send(new GetAssistantProductAvailabilityQuery(productId), cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<InventoryAssistantAvailability>(result.Error);
        }
        AssistantAvailabilityResponse value = result.Value;
        return new InventoryAssistantAvailability(value.ProductId, value.OnHand, value.Reserved, value.Quarantined, value.Available, value.WarehouseCount);
    }

    public async Task<Result<IReadOnlyList<InventoryIntelligenceStock>>> ListStocksAsync(Guid? productId, CancellationToken cancellationToken)
    {
        if (!await caller.IsAuthorizedAsync("warehouses:read"))
        {
            return Result.Failure<IReadOnlyList<InventoryIntelligenceStock>>(Denied);
        }
        Result<IReadOnlyList<StockAdminResponse>> result = await sender.Send(new GetIntelligenceStocksQuery(null, productId), cancellationToken);
        return result.IsFailure ? Result.Failure<IReadOnlyList<InventoryIntelligenceStock>>(result.Error)
            : Result.Success<IReadOnlyList<InventoryIntelligenceStock>>([.. result.Value.Select(row => new InventoryIntelligenceStock(row.Id, row.Product.Id, row.Warehouse.Id, row.Available))]);
    }
}
