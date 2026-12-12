namespace OrderPro.Modules.Ordering.PublicApi;

public sealed record OrderingShipmentItemLookup(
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
