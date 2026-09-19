namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminOrderDetailResponse(
    Guid Id,
    Guid CustomerId,
    Guid UserId,
    string Status,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long TotalMinorUnits,
    string Currency,
    DateTime CreatedAtUtc,
    IReadOnlyList<AdminOrderLineResponse> Lines);
