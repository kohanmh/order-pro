

namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminReturnLineResponse(
    Guid Id,
    Guid OrderLineId,
    int Quantity,
    string ProductNameSnapshot,
    string ProductSkuSnapshot,
    long UnitPriceMinorUnits,
    string Reason);
