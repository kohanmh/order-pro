using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ValidateCartCoupon;

public sealed record CartCouponValidationResponse(
    bool Valid,
    string? Code,
    string ReasonCode,
    long DiscountMinorUnits,
    CartResponse Cart,
    bool Replayed);
