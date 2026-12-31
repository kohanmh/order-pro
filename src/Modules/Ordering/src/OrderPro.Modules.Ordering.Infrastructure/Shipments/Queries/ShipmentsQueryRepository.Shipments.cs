using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Shipments.Queries;

namespace OrderPro.Modules.Ordering.Infrastructure.Shipments.Queries;

internal sealed partial class ShipmentsQueryRepository
{
    public Task<ShipmentRow?> GetShipmentAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                s.[Id],
                s.[ShipmentNumber],
                s.[OrderId],
                s.[RouteStopId],
                s.[WarehouseId],
                s.[WarehouseCode],
                s.[Status],
                s.[PackedAtUtc],
                s.[ShippedAtUtc],
                s.[DeliveredAtUtc],
                s.[RowVersion]
            FROM [ordering].Shipments AS s
            WHERE s.Id = @ShipmentId;
            """;
        return executor.QuerySingleOrDefaultAsync<ShipmentRow>(QueryConsistency.Strong, "ordering.shipment.detail", sql, new { ShipmentId = shipmentId }, cancellationToken);
    }
    public Task<IReadOnlyList<ShipmentRow>> GetShipmentsAsync(Guid? orderId, string? status, string? search, bool hasStatusMatch, string[] matchedStatuses, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                s.Id,
                s.ShipmentNumber,
                s.OrderId,
                s.RouteStopId,
                s.WarehouseId,
                s.WarehouseCode,
                s.Status,
                s.PackedAtUtc,
                s.ShippedAtUtc,
                s.DeliveredAtUtc,
                s.RowVersion
            FROM [ordering].Shipments AS s
            WHERE (@OrderId IS NULL OR s.OrderId = @OrderId)
              AND (@Status IS NULL OR s.Status = @Status)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                    OR ISNULL(s.ShipmentNumber, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(s.WarehouseCode, N'') LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(32), s.Status) LIKE N'%' + @Search + N'%'
                    OR (@HasStatusMatch = 1 AND s.Status IN @Statuses)
                  )
            ORDER BY s.CreatedAtUtc DESC, s.Id DESC;
            """;
        return executor.QueryAsync<ShipmentRow>(QueryConsistency.Strong, "ordering.shipment.list", sql,
            new { OrderId = orderId, Status = status, Search = search, HasStatusMatch = hasStatusMatch ? 1 : 0, Statuses = hasStatusMatch ? matchedStatuses : [string.Empty] }, cancellationToken);
    }
}
