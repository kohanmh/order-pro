namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminCartResponse(
    Guid Id,
    Guid UserId,
    Guid CustomerId,
    Guid? StoreId,
    string CouponCodes,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);
