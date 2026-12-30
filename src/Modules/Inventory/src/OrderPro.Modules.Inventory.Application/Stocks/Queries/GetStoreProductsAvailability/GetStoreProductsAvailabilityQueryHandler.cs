using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.Shared;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductsAvailability;

internal sealed class GetStoreProductsAvailabilityQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi,
    ICatalogApi catalogApi,
    SellableStockRequestCache cache)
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

        Guid[] productIds = [.. request.ProductIds.Where(id => id != Guid.Empty).Distinct()];
        if (productIds.Length == 0)
        {
            return (StoreProductAvailabilityResponse[])[];
        }

        Result<IReadOnlyDictionary<Guid, Guid>> branches = await StoreAvailabilityScope.ResolveProductBranchesAsync(
            catalogApi,
            customerApi,
            request.StoreId,
            productIds,
            request.VendorBranchId,
            cancellationToken);
        if (branches.IsFailure)
        {
            return Result.Failure<IReadOnlyList<StoreProductAvailabilityResponse>>(branches.Error);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = new List<StoreProductAvailabilityResponse>(productIds.Length);
        foreach (IGrouping<Guid, Guid> branchGroup in productIds.GroupBy(id => branches.Value[id]))
        {
            IReadOnlyList<Guid> warehouseIds = await StoreAvailabilityScope.LoadWarehouseIdsAsync(
                connection,
                [branchGroup.Key],
                cancellationToken);
            if (warehouseIds.Count > 1)
            {
                return Result.Failure<IReadOnlyList<StoreProductAvailabilityResponse>>(StockErrors.DistributorWarehouseAmbiguous);
            }

            if (warehouseIds.Count == 0)
            {
                return Result.Failure<IReadOnlyList<StoreProductAvailabilityResponse>>(StockErrors.WarehouseScopeUnknown);
            }

            foreach (Guid[] batch in branchGroup.Chunk(SellableStockSql.MaxBulkPairs))
            {
                string stockSql =
                    $"""
                    SELECT
                        s.ProductId,
                        {SellableStockSql.RowAvailableS} AS Available
                    FROM [inventory].Stocks AS s
                    WHERE s.IsActive = 1
                      AND s.WarehouseId = @WarehouseId
                      AND s.ProductId IN @ProductIds;
                    """;

                var available = (await connection.QueryAsync<StockRow>(
                    new CommandDefinition(
                        stockSql,
                        new { WarehouseId = warehouseIds[0], ProductIds = batch },
                        cancellationToken: cancellationToken)))
                    .ToDictionary(row => row.ProductId, row => row.Available);

                foreach (Guid productId in batch)
                {
                    decimal quantity = available.GetValueOrDefault(productId);
                    cache.Set(productId, branchGroup.Key, quantity);
                    rows.Add(new StoreProductAvailabilityResponse(
                        productId,
                        request.StoreId,
                        quantity,
                        warehouseIds.Count,
                        branchGroup.Key));
                }
            }
        }

        var byProduct = rows.ToDictionary(row => row.ProductId);
        return productIds.Select(id => byProduct[id]).ToArray();
    }

    private sealed record StockRow(Guid ProductId, decimal Available);
}
