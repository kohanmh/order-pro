

namespace OrderPro.Modules.Ordering.Application.Shipments;

public sealed record ShipmentAllocationResponse(
    Guid Id,
    Guid ReservationId,
    decimal Quantity,
    string LotNumberSnapshot,
    DateOnly? ExpiresAtSnapshot,
    long UnitCostMinorUnitsSnapshot,
    DateTime? CommittedAtUtc);
