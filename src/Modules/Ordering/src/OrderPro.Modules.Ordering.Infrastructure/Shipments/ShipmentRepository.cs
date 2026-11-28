using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentAllocations;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Shipments;

internal sealed class ShipmentRepository(OrderingDbContext context) : IShipmentRepository
{
    public Task<Shipment?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Shipments.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Shipment>> ListAsync(
        Guid? orderId,
        ShipmentStatus? status,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Shipment> query = context.Shipments.AsNoTracking();
        if (orderId.HasValue)
        {
            query = query.Where(x => x.OrderId == orderId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(x => x.Status == status.Value);
        }

        return await query.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ShipmentItem>> ListItemsAsync(
        Guid shipmentId,
        CancellationToken cancellationToken = default) =>
        await context.ShipmentItems.Where(x => x.ShipmentId == shipmentId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Shipment>> ListByRouteStopIdsAsync(
        IReadOnlyCollection<Guid> routeStopIds,
        CancellationToken cancellationToken = default)
    {
        if (routeStopIds.Count == 0)
        {
            return [];
        }

        return await context.Shipments
            .Where(x => x.RouteStopId.HasValue && routeStopIds.Contains(x.RouteStopId.Value))
            .OrderBy(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ShipmentItem>> ListItemsByOrderLineIdAsync(
        Guid orderLineId,
        CancellationToken cancellationToken = default) =>
        await context.ShipmentItems.Where(x => x.OrderLineId == orderLineId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ShipmentAllocation>> ListAllocationsAsync(
        IReadOnlyCollection<Guid> shipmentItemIds,
        CancellationToken cancellationToken = default)
    {
        if (shipmentItemIds.Count == 0)
        {
            return [];
        }

        return await context.ShipmentAllocations
            .Where(x => shipmentItemIds.Contains(x.ShipmentItemId))
            .ToListAsync(cancellationToken);
    }

    public void Insert(Shipment shipment) => context.Shipments.Add(shipment);

    public void InsertItem(ShipmentItem item) => context.ShipmentItems.Add(item);

    public void InsertAllocation(ShipmentAllocation allocation) => context.ShipmentAllocations.Add(allocation);
}
