

namespace OrderPro.Modules.Ordering.Application.Shipments;

public sealed record ProductSubstitutionResponse(
    Guid Id,
    Guid OrderLineId,
    Guid SubstituteProductId,
    int Quantity,
    long UnitPriceMinorUnits,
    string Status,
    string Reason);
