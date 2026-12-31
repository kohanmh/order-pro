using OrderPro.Modules.Ordering.Application.Shipments.Queries;

namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.Persistence;

internal partial interface IShipmentsQueryRepository
{
    Task<ShipmentRow?> GetShipmentAsync(Guid shipmentId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ShipmentRow>> GetShipmentsAsync(Guid? orderId, string? status, string? search, bool hasStatusMatch, string[] matchedStatuses, CancellationToken cancellationToken);
}
