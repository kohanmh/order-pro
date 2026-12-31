using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Shipments;
using OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipmentItem;

namespace OrderPro.Modules.Ordering.Infrastructure.Shipments.Queries;

internal sealed partial class ShipmentsQueryRepository
{
    public Task<ShipmentItemLookupResponse?> GetShipmentItemAsync(Guid shipmentItemId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                i.Id,
                i.ShipmentId,
                s.OrderId,
                i.OrderLineId,
                s.RouteStopId,
                s.Status AS ShipmentStatus,
                i.Quantity,
                i.DeliveredQuantity,
                i.DamagedQuantity,
                s.WarehouseId
            FROM [ordering].ShipmentItems AS i
            INNER JOIN [ordering].Shipments AS s ON s.Id = i.ShipmentId
            WHERE i.Id = @ShipmentItemId;
            """;
        return executor.QuerySingleOrDefaultAsync<ShipmentItemLookupResponse>(QueryConsistency.Strong, "ordering.shipments.getshipmentitem", sql, new { ShipmentItemId = shipmentItemId }, cancellationToken);
    }
}
