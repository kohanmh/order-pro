

namespace OrderPro.Modules.Ordering.Application.Shipments;

public sealed record ShipmentResponse(
    Guid Id,
    string ShipmentNumber,
    Guid OrderId,
    Guid? RouteStopId,
    Guid? WarehouseId,
    string WarehouseCode,
    string Status,
    DateTime? PackedAtUtc,
    DateTime? ShippedAtUtc,
    DateTime? DeliveredAtUtc,
    string RowVersion,
    bool Replayed,
    IReadOnlyList<ShipmentItemResponse> Items);
