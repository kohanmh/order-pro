using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Shipments.Queries;

namespace OrderPro.Modules.Ordering.Infrastructure.Shipments.Queries;

internal sealed partial class ShipmentsQueryRepository
{
    public Task<IReadOnlyList<ItemRow>> LoadItemsAsync(Guid[] shipmentIds, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                i.Id,
                i.ShipmentId,
                i.OrderLineId,
                i.SubstitutionId,
                i.Quantity,
                i.DeliveredQuantity,
                i.ShortQuantity,
                i.DamagedQuantity
            FROM [ordering].ShipmentItems AS i
            WHERE i.ShipmentId IN @ShipmentIds
            ORDER BY i.Id;
            """;
        return executor.QueryAsync<ItemRow>(QueryConsistency.Strong, "ordering.shipment.items", sql, new { ShipmentIds = shipmentIds }, cancellationToken);
    }
    public Task<IReadOnlyList<AllocationRow>> LoadAllocationsAsync(Guid[] itemIds, CancellationToken cancellationToken)
    {
        const string sql = """
                SELECT
                    a.Id,
                    a.ShipmentItemId,
                    a.ReservationId,
                    a.Quantity,
                    a.LotNumberSnapshot,
                    a.ExpiresAtSnapshot,
                    a.UnitCostMinorUnitsSnapshot,
                    a.CommittedAtUtc
                FROM [ordering].ShipmentAllocations AS a
                WHERE a.ShipmentItemId IN @ItemIds
                ORDER BY a.Id;
                """;
        return executor.QueryAsync<AllocationRow>(QueryConsistency.Strong, "ordering.shipment.allocations", sql, new { ItemIds = itemIds }, cancellationToken);
    }
}
