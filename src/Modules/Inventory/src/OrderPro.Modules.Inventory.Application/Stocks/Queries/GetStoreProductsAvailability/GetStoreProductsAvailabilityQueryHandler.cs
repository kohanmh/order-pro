using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Customers;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductsAvailability;

internal sealed class GetStoreProductsAvailabilityQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStoreVendorBranchClient storeVendorBranches)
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

        Result<IReadOnlyList<Guid>> branches;
        if (request.VendorBranchId is Guid explicitBranch && explicitBranch != Guid.Empty)
        {
            branches = new[] { explicitBranch };
        }
        else
        {
            branches = await storeVendorBranches.GetVendorBranchIdsAsync(
                request.StoreId,
                cancellationToken);
            if (branches.IsFailure)
            {
                return Result.Failure<IReadOnlyList<StoreProductAvailabilityResponse>>(branches.Error);
            }
        }

        Guid vendorBranchId = branches.Value.FirstOrDefault(id => id != Guid.Empty);
        if (vendorBranchId == Guid.Empty)
        {
            return Zero(request.StoreId, productIds);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string warehouseSql =
            """
            SELECT TOP (1) w.Id
            FROM [inventory].Warehouses AS w
            WHERE w.IsActive = 1
              AND w.VendorBranchId = @VendorBranchId
            ORDER BY w.Code, w.Id;
            """;

        Guid? warehouseId = await connection.QuerySingleOrDefaultAsync<Guid?>(
            new CommandDefinition(
                warehouseSql,
                new { VendorBranchId = vendorBranchId },
                cancellationToken: cancellationToken));
        if (warehouseId is null || warehouseId == Guid.Empty)
        {
            return Zero(request.StoreId, productIds);
        }

        const string stockSql =
            """
            SELECT
                s.ProductId,
                CASE
                    WHEN s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity < 0
                    THEN CAST(0 AS decimal(12,2))
                    ELSE s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity
                END AS Available
            FROM [inventory].Stocks AS s
            WHERE s.IsActive = 1
              AND s.WarehouseId = @WarehouseId
              AND s.ProductId IN @ProductIds;
            """;

        var available = (await connection.QueryAsync<StockRow>(
            new CommandDefinition(
                stockSql,
                new { WarehouseId = warehouseId.Value, ProductIds = productIds },
                cancellationToken: cancellationToken)))
            .ToDictionary(row => row.ProductId, row => row.Available);

        return productIds
            .Select(id => new StoreProductAvailabilityResponse(
                id,
                request.StoreId,
                available.GetValueOrDefault(id),
                1))
            .ToArray();
    }

    private static StoreProductAvailabilityResponse[] Zero(
        Guid storeId,
        IReadOnlyList<Guid> productIds) =>
        [.. productIds.Select(id => new StoreProductAvailabilityResponse(id, storeId, 0, 0))];

    private sealed record StockRow(Guid ProductId, decimal Available);
}
