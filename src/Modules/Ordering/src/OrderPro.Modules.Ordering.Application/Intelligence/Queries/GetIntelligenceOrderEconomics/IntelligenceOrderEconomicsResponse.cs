

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrderEconomics;

public sealed record IntelligenceOrderEconomicsResponse(
    Guid OrderId,
    long GrossMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long NetMinorUnits,
    string Currency);
