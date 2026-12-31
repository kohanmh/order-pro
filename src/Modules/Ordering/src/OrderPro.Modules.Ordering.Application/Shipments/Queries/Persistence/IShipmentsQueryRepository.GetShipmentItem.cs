using OrderPro.Modules.Ordering.Application.Shipments;
using OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipmentItem;

namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.Persistence;

internal partial interface IShipmentsQueryRepository
{
    Task<ShipmentItemLookupResponse?> GetShipmentItemAsync(Guid shipmentItemId, CancellationToken cancellationToken);
}
