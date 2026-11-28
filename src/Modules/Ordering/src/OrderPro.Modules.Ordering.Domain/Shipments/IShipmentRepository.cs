using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentAllocations;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;

namespace OrderPro.Modules.Ordering.Domain.Shipments;

public interface IShipmentRepository
{
    Task<Shipment?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Shipment>> ListAsync(
        Guid? orderId,
        ShipmentStatus? status,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ShipmentItem>> ListItemsAsync(Guid shipmentId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ShipmentAllocation>> ListAllocationsAsync(
        IReadOnlyCollection<Guid> shipmentItemIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Shipment>> ListByRouteStopIdsAsync(
        IReadOnlyCollection<Guid> routeStopIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ShipmentItem>> ListItemsByOrderLineIdAsync(
        Guid orderLineId,
        CancellationToken cancellationToken = default);

    void Insert(Shipment shipment);

    void InsertItem(ShipmentItem item);

    void InsertAllocation(ShipmentAllocation allocation);
}
