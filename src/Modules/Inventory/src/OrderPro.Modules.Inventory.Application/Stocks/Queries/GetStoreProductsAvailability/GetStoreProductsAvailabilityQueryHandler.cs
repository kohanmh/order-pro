using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductsAvailability;

internal sealed class GetStoreProductsAvailabilityQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi)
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<Guid> warehouseIds = await StoreAvailabilityScope.LoadWarehouseIdsAsync(
            connection,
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

        const string stockSql =
            """
            SELECT
                s.ProductId,
                SUM(
                    CASE
                        WHEN s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity < 0
                        THEN CAST(0 AS decimal(12,2))
                        ELSE s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity
                    END) AS Available
            FROM [inventory].Stocks AS s
            WHERE s.IsActive = 1
              AND s.WarehouseId IN @WarehouseIds
              AND s.ProductId IN @ProductIds
            GROUP BY s.ProductId;
            """;

        var available = (await connection.QueryAsync<StockRow>(
            new CommandDefinition(
                stockSql,
                new { WarehouseIds = warehouseIds, ProductIds = productIds },
                cancellationToken: cancellationToken)))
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

    private sealed record StockRow(Guid ProductId, decimal Available);
}
