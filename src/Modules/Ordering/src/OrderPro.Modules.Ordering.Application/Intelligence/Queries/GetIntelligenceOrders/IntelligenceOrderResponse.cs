

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;

public sealed record IntelligenceOrderResponse(
    Guid Id,
    Guid UserId,
    Guid CustomerId,
    string Status,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long TotalMinorUnits,
    string Currency,
    DateTime CreatedAtUtc,
    IReadOnlyList<IntelligenceOrderLineResponse> Lines);
