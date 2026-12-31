using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentAllocations;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Shipments;

internal sealed class ShipmentCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<Shipment, Guid, OrderingDbContext>(context), IShipmentCommandRepository
{
    public override Task<Shipment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<Shipment>(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Shipment>> ListAsync(
        Guid? orderId,
        ShipmentStatus? status,
        CancellationToken cancellationToken = default)
    {
        return await LoadRelatedOrderedAsync<Shipment, DateTime>(x => (!orderId.HasValue || x.OrderId == orderId) && (!status.HasValue || x.Status == status), x => x.CreatedAtUtc, true, false, cancellationToken);
    }

    public async Task<IReadOnlyList<ShipmentItem>> ListItemsAsync(
        Guid shipmentId,
        CancellationToken cancellationToken = default) =>
        await LoadRelatedAsync<ShipmentItem>(x => x.ShipmentId == shipmentId, cancellationToken);

    public async Task<IReadOnlyList<Shipment>> ListByRouteStopIdsAsync(
        IReadOnlyCollection<Guid> routeStopIds,
        CancellationToken cancellationToken = default)
    {
        if (routeStopIds.Count == 0)
        {
            return [];
        }

        return await LoadRelatedOrderedAsync<Shipment, Guid>(x => x.RouteStopId.HasValue && routeStopIds.Contains(x.RouteStopId.Value), x => x.Id, false, true, cancellationToken);
    }

    public async Task<IReadOnlyList<ShipmentItem>> ListItemsByOrderLineIdAsync(
        Guid orderLineId,
        CancellationToken cancellationToken = default) =>
        await LoadRelatedAsync<ShipmentItem>(x => x.OrderLineId == orderLineId, cancellationToken);

    public async Task<IReadOnlyList<ShipmentAllocation>> ListAllocationsAsync(
        IReadOnlyCollection<Guid> shipmentItemIds,
        CancellationToken cancellationToken = default)
    {
        if (shipmentItemIds.Count == 0)
        {
            return [];
        }

        return await LoadRelatedAsync<ShipmentAllocation>(x => shipmentItemIds.Contains(x.ShipmentItemId), cancellationToken);
    }

    public void InsertItem(ShipmentItem item) => AddRelated(item);

    public void InsertAllocation(ShipmentAllocation allocation) => AddRelated(allocation);
}
