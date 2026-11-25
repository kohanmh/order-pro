using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.ValidateCoupon;

public sealed record ValidateCouponQuery(string Code) : IQuery<CouponValidationResponse>;

public sealed record CouponValidationResponse(bool Valid, Guid? DiscountId, string Message);
