

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceCarts;

public sealed record IntelligenceCartResponse(
    Guid Id,
    Guid UserId,
    Guid CustomerId,
    Guid? StoreId,
    int ItemCount,
    long SubtotalMinorUnits,
    string Currency,
    DateTime UpdatedAtUtc);
