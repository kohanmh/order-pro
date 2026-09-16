using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Shipments;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.CreateShipment;

public sealed record CreateShipmentAllocation(
    Guid ReservationId,
    decimal Quantity,
    string LotNumber,
    DateOnly? ExpiresAt,
    long UnitCostMinorUnits);

public sealed record CreateShipmentItem(
    Guid OrderLineId,
    Guid? SubstitutionId,
    int Quantity,
    IReadOnlyList<CreateShipmentAllocation> Allocations);

public sealed record CreateShipmentCommand(
    Guid ActorId,
    string ShipmentNumber,
    Guid OrderId,
    Guid? RouteStopId,
    Guid WarehouseId,
    string WarehouseCode,
    IReadOnlyList<CreateShipmentItem> Items,
    string IdempotencyKey) : ICommand<ShipmentResponse>;
