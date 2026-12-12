using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;
using OrderPro.Modules.Inventory.Domain.Lots;

namespace OrderPro.Modules.Inventory.Application.Lots.Queries.GetLot;

internal sealed class GetLotQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalog)
    : IQueryHandler<GetLotQuery, InventoryLotResponse>
{
    public async Task<Result<InventoryLotResponse>> Handle(GetLotQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        string sql =
           $"""
            SELECT
                l.[Id] AS {nameof(InventoryLotMapping.LotRow.Id)}, 
                l.[ProductId] AS {nameof(InventoryLotMapping.LotRow.ProductId)}, 
                l.[WarehouseId] AS {nameof(InventoryLotMapping.LotRow.WarehouseId)}, 
                l.[LotNumber] AS {nameof(InventoryLotMapping.LotRow.LotNumber)}, 
                l.[ManufacturedAt] AS {nameof(InventoryLotMapping.LotRow.ManufacturedAt)}, 
                l.[ExpiresAt] AS {nameof(InventoryLotMapping.LotRow.ExpiresAt)},
                l.[Quantity] AS {nameof(InventoryLotMapping.LotRow.Quantity)}, 
                l.[ReservedQuantity] AS {nameof(InventoryLotMapping.LotRow.ReservedQuantity)},
                CASE 
                    WHEN l.[Quantity] - l.[ReservedQuantity] < 0 
                    THEN CAST(0 AS decimal(12,2))
                    ELSE l.[Quantity] - l.[ReservedQuantity] 
                END AS {nameof(InventoryLotMapping.LotRow.AvailableQuantity)},
                l.[UnitCost] AS {nameof(InventoryLotMapping.LotRow.UnitCost)}, 
                l.[Status] AS {nameof(InventoryLotMapping.LotRow.Status)}, 
                l.[SupplierReference] AS {nameof(InventoryLotMapping.LotRow.SupplierReference)}, 
                l.[QuarantineReason] AS {nameof(InventoryLotMapping.LotRow.QuarantineReason)}, 
                l.[RowVersion] AS {nameof(InventoryLotMapping.LotRow.RowVersion)},
                w.[Name] AS {nameof(InventoryLotMapping.LotRow.WarehouseName)}
            FROM [inventory].[InventoryLots] AS l
            LEFT JOIN [inventory].[Warehouses] AS w ON w.[Id] = l.[WarehouseId]
            WHERE l.[Id] = @LotId;
            """;

        InventoryLotMapping.LotRow? row = await connection.QuerySingleOrDefaultAsync<InventoryLotMapping.LotRow>(
                new CommandDefinition(sql, new { request.LotId }, cancellationToken: cancellationToken));

        if (row is null)
        {
            return Result.Failure<InventoryLotResponse>(InventoryLotErrors.NotFound(request.LotId));
        }

        IReadOnlyDictionary<Guid, string> productNames = await InventoryLotMapping.LoadProductNamesAsync(
            catalog,
            [row.ProductId],
            cancellationToken);

        return InventoryLotMapping.Map(row, productNames);
    }
}
