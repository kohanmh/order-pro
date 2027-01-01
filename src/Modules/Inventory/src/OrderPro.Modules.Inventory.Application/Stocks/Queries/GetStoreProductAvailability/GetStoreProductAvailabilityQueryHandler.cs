using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.Shared;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

internal sealed class GetStoreProductAvailabilityQueryHandler(
    IStocksQueryRepository repository,
    ICustomerDirectoryApi customerApi, ICatalogProductDirectoryApi catalogApi, SellableStockRequestCache cache)
    : IQueryHandler<GetStoreProductAvailabilityQuery, StoreProductAvailabilityResponse>
{
    public async Task<Result<StoreProductAvailabilityResponse>> Handle(
        GetStoreProductAvailabilityQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ProductId == Guid.Empty)
        {
            return Result.Failure<StoreProductAvailabilityResponse>(StockErrors.IdentifiersRequired);
        }

        if (request.StoreId == Guid.Empty)
        {
            return Result.Failure<StoreProductAvailabilityResponse>(StockErrors.StoreRequired);
        }

        Result<IReadOnlyDictionary<Guid, Guid>> branches = await StoreAvailabilityScope.ResolveProductBranchesAsync(
            catalogApi,
            customerApi,
            request.StoreId,
            [request.ProductId],
            request.VendorBranchId,
            cancellationToken);
        if (branches.IsFailure)
        {
            return Result.Failure<StoreProductAvailabilityResponse>(branches.Error);
        }

        if (!branches.Value.TryGetValue(request.ProductId, out Guid vendorBranchId))
        {
            return Result.Failure<StoreProductAvailabilityResponse>(StockErrors.BranchRequired);
        }

        if (cache.TryGet(request.ProductId, vendorBranchId, out decimal cached))
        {
            return new StoreProductAvailabilityResponse(
                request.ProductId,
                request.StoreId,
                cached,
                1,
                vendorBranchId);
        }

        IReadOnlyList<Guid> warehouseIds = await StoreAvailabilityScope.LoadWarehouseIdsAsync(
            repository,
            [vendorBranchId],
            cancellationToken);
        if (warehouseIds.Count > 1)
        {
            return Result.Failure<StoreProductAvailabilityResponse>(StockErrors.DistributorWarehouseAmbiguous);
        }


        if (warehouseIds.Count == 0)
        {
            return Result.Failure<StoreProductAvailabilityResponse>(StockErrors.WarehouseScopeUnknown);
        }
        decimal? available = await repository.GetStoreProductAvailabilityAsync(request.ProductId, warehouseIds, cancellationToken);

        decimal quantity = available ?? 0;
        cache.Set(request.ProductId, vendorBranchId, quantity);
        return new StoreProductAvailabilityResponse(
            request.ProductId,
            request.StoreId,
            quantity,
            warehouseIds.Count,
            vendorBranchId);
    }
}
