namespace OrderPro.Modules.Ordering.Application.Carts;

public sealed record CartResponse(
    Guid Id,
    Guid CustomerId,
    Guid? StoreId,
    IReadOnlyList<string> CouponCodes,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TotalMinorUnits,
    string Currency,
    string RowVersion,
    bool Replayed,
    IReadOnlyList<CartItemResponse> Items);
