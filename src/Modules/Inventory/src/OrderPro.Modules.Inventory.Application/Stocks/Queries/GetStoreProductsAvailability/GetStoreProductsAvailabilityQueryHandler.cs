using OrderPro.Modules.Inventory.Application.Stocks.Queries;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductsAvailability;

internal sealed class GetStoreProductsAvailabilityQueryHandler(
    IStocksQueryRepository repository,
    ICustomerDirectoryApi customerApi)
    : IQueryHandler<GetStoreProductsAvailabilityQuery, IReadOnlyList<StoreProductAvailabilityResponse>>
{
    public async Task<Result<IReadOnlyList<StoreProductAvailabilityResponse>>> Handle(
        GetStoreProductsAvailabilityQuery request,
        CancellationToken cancellationToken)
    {
        if (request.StoreId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<StoreProductAvailabilityResponse>>(StockErrors.StoreRequired);
        }

        Guid[] productIds = request.ProductIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .Take(500)
            .ToArray();
        if (productIds.Length == 0)
        {
            return (StoreProductAvailabilityResponse[])[];
        }

        Result<IReadOnlyList<Guid>> branches = await StoreAvailabilityScope.ResolveVendorBranchIdsAsync(
            customerApi,
            request.StoreId,
            request.VendorBranchId,
            cancellationToken);
        if (branches.IsFailure)
        {
            return Result.Failure<IReadOnlyList<StoreProductAvailabilityResponse>>(branches.Error);
        }

        if (branches.Value.Count == 0)
        {
            return Zero(request.StoreId, productIds);
        }

        IReadOnlyList<Guid> warehouseIds = await StoreAvailabilityScope.LoadWarehouseIdsAsync(
            repository,
            branches.Value,
            cancellationToken);
        if (request.ForReservation)
        {
            warehouseIds = [.. warehouseIds.Take(1)];
        }
        if (warehouseIds.Count == 0)
        {
            return Zero(request.StoreId, productIds);
        }


        var available = (await repository.GetStoreProductsAvailabilityAsync(warehouseIds, productIds, cancellationToken))
            .ToDictionary(row => row.ProductId, row => row.Available);

        return productIds
            .Select(id => new StoreProductAvailabilityResponse(
                id,
                request.StoreId,
                available.GetValueOrDefault(id),
                warehouseIds.Count))
            .ToArray();
    }

    private static StoreProductAvailabilityResponse[] Zero(
        Guid storeId,
        IReadOnlyList<Guid> productIds) =>
        [.. productIds.Select(id => new StoreProductAvailabilityResponse(id, storeId, 0, 0))];

    internal sealed record StockRow(Guid ProductId, decimal Available);
}
