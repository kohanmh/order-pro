using OrderPro.Modules.Inventory.Application.Stocks.Queries;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

internal sealed class GetStoreProductAvailabilityQueryHandler(
    IStocksQueryRepository repository,
    ICustomerDirectoryApi customerApi)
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

        Result<IReadOnlyList<Guid>> branches = await StoreAvailabilityScope.ResolveVendorBranchIdsAsync(
            customerApi,
            request.StoreId,
            request.VendorBranchId,
            cancellationToken);
        if (branches.IsFailure)
        {
            return Result.Failure<StoreProductAvailabilityResponse>(branches.Error);
        }

        if (branches.Value.Count == 0)
        {
            return Zero(request);
        }

        IReadOnlyList<Guid> warehouseIds = await StoreAvailabilityScope.LoadWarehouseIdsAsync(
            repository,
            branches.Value,
            cancellationToken);
        if (warehouseIds.Count == 0)
        {
            return Zero(request);
        }


        decimal? available = await repository.GetStoreProductAvailabilityAsync(request.ProductId, warehouseIds, cancellationToken);

        return new StoreProductAvailabilityResponse(
            request.ProductId,
            request.StoreId,
            available ?? 0,
            warehouseIds.Count);
    }

    private static StoreProductAvailabilityResponse Zero(GetStoreProductAvailabilityQuery request) =>
        new(request.ProductId, request.StoreId, 0, 0);
}
