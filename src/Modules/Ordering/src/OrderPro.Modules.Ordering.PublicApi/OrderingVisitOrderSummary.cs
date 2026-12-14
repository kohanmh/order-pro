namespace OrderPro.Modules.Ordering.PublicApi;

public sealed record OrderingVisitOrderSummary(
    Guid Id,
    DateTime CreatedAtUtc,
    long TotalMinorUnits,
    string Currency);
