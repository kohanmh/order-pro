using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Customers;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

internal sealed class GetStoreProductAvailabilityQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStoreVendorBranchClient storeVendorBranches)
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
                return Result.Failure<StoreProductAvailabilityResponse>(branches.Error);
            }
        }

        Guid vendorBranchId = branches.Value.FirstOrDefault(id => id != Guid.Empty);
        if (vendorBranchId == Guid.Empty)
        {
            return Zero(request);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string warehouseSql =
            """
            SELECT w.Id
            FROM [inventory].Warehouses AS w
            WHERE w.IsActive = 1
              AND w.VendorBranchId = @VendorBranchId
            ORDER BY w.Code, w.Id;
            """;

        List<Guid> warehouseIds = (await connection.QueryAsync<Guid>(
            new CommandDefinition(
                warehouseSql,
                new { VendorBranchId = vendorBranchId },
                cancellationToken: cancellationToken))).AsList();
        if (warehouseIds.Count == 0)
        {
            return Zero(request);
        }

        Guid warehouseId = warehouseIds[0];
        const string stockSql =
            """
            SELECT
                CASE
                    WHEN s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity < 0
                    THEN CAST(0 AS decimal(12,2))
                    ELSE s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity
                END
            FROM [inventory].Stocks AS s
            WHERE s.IsActive = 1
              AND s.ProductId = @ProductId
              AND s.WarehouseId = @WarehouseId;
            """;

        decimal? available = await connection.QuerySingleOrDefaultAsync<decimal?>(
            new CommandDefinition(
                stockSql,
                new { request.ProductId, WarehouseId = warehouseId },
                cancellationToken: cancellationToken));

        return new StoreProductAvailabilityResponse(
            request.ProductId,
            request.StoreId,
            available ?? 0,
            warehouseIds.Count);
    }

    private static StoreProductAvailabilityResponse Zero(GetStoreProductAvailabilityQuery request) =>
        new(request.ProductId, request.StoreId, 0, 0);
}
