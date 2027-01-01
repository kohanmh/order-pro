namespace OrderPro.Modules.Ordering.PublicApi.Intelligence;

public sealed record OrderingIntelligenceOrder(
    Guid Id,
    Guid CustomerId,
    string Status,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long TotalMinorUnits,
    string Currency,
    DateTime CreatedAtUtc);
