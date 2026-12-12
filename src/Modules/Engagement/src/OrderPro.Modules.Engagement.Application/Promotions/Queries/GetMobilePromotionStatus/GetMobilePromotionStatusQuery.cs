using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;

public sealed record GetMobilePromotionStatusQuery(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    Guid PromotionId,
    Guid? CartId,
    string? CartRowVersion,
    string BearerToken,
    CustomerStorefrontAudience? Storefront = null,
    PromotionCartSnapshot? PreloadedCart = null,
    Guid PricingUserId = default,
    bool IsVisitorSession = false)
    : IQuery<MobilePromotionStatusResponse>;
