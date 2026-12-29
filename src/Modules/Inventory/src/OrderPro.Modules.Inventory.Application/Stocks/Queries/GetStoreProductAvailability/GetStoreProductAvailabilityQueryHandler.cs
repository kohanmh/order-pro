using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.Shared;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

internal sealed class GetStoreProductAvailabilityQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi,
    ICatalogApi catalogApi)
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<Guid> warehouseIds = await StoreAvailabilityScope.LoadWarehouseIdsAsync(
            connection,
            [vendorBranchId],
            cancellationToken);
        if (warehouseIds.Count == 0)
        {
            return Result.Failure<StoreProductAvailabilityResponse>(StockErrors.WarehouseScopeUnknown);
        }

        string stockSql =
            $"""
            SELECT
                SUM({SellableStockSql.RowAvailableS})
            FROM [inventory].Stocks AS s
            WHERE s.IsActive = 1
              AND s.ProductId = @ProductId
              AND s.WarehouseId IN @WarehouseIds;
            """;

        decimal? available = await connection.QuerySingleOrDefaultAsync<decimal?>(
            new CommandDefinition(
                stockSql,
                new { request.ProductId, WarehouseIds = warehouseIds },
                cancellationToken: cancellationToken));

        return new StoreProductAvailabilityResponse(
            request.ProductId,
            request.StoreId,
            available ?? 0,
            warehouseIds.Count,
            vendorBranchId);
    }
}
