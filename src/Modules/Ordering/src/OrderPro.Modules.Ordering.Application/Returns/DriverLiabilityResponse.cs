

namespace OrderPro.Modules.Ordering.Application.Returns;

public sealed record DriverLiabilityResponse(
    Guid Id,
    Guid DriverId,
    Guid RouteId,
    Guid OrderLineId,
    Guid ProductId,
    int Quantity,
    long UnitPriceMinorUnits,
    long AmountMinorUnits,
    string Reason,
    string Status,
    string Note,
    string RowVersion,
    bool Replayed);
