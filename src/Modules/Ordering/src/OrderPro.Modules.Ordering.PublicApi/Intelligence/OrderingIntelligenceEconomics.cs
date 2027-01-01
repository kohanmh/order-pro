namespace OrderPro.Modules.Ordering.PublicApi.Intelligence;

public sealed record OrderingIntelligenceEconomics(
    Guid OrderId,
    long GrossMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long NetMinorUnits,
    string Currency);
