using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;
using OrderPro.Modules.Inventory.Domain.Lots;

namespace OrderPro.Modules.Inventory.Application.Lots.Queries.GetLot;

internal sealed class GetLotQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalog)
    : IQueryHandler<GetLotQuery, InventoryLotResponse>
{
    public async Task<Result<InventoryLotResponse>> Handle(GetLotQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                l.Id, l.ProductId, l.WarehouseId, l.LotNumber, l.ManufacturedAt, l.ExpiresAt,
                l.Quantity, l.ReservedQuantity,
                CASE WHEN l.Quantity - l.ReservedQuantity < 0 THEN CAST(0 AS decimal(12,2))
                     ELSE l.Quantity - l.ReservedQuantity END AS AvailableQuantity,
                l.UnitCost, l.Status, l.SupplierReference, l.QuarantineReason, l.RowVersion,
                w.Name AS WarehouseName
            FROM [inventory].InventoryLots AS l
            LEFT JOIN [inventory].Warehouses AS w ON w.Id = l.WarehouseId
            WHERE l.Id = @LotId;
            """;

        InventoryLotMapping.LotRow? row =
            await connection.QuerySingleOrDefaultAsync<InventoryLotMapping.LotRow>(new CommandDefinition(sql, new { request.LotId }, cancellationToken: cancellationToken));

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
