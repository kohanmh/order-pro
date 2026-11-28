

namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminCartUserResponse(
    Guid Id,
    string Fullname,
    string Mobile);

public sealed record AdminCartResponse(
    Guid Id,
    AdminCartUserResponse User,
    string Customer,
    string Store,
    int ItemCount,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string CouponCodes);
