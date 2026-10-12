using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipmentItem;

public sealed record ShipmentItemLookupResponse(
    Guid Id,
    Guid ShipmentId,
    Guid OrderId,
    Guid OrderLineId,
    Guid? RouteStopId,
    string ShipmentStatus,
    int Quantity,
    int DeliveredQuantity,
    int DamagedQuantity,
    Guid? WarehouseId);

public sealed record GetShipmentItemQuery(Guid ShipmentItemId) : IQuery<ShipmentItemLookupResponse>;
