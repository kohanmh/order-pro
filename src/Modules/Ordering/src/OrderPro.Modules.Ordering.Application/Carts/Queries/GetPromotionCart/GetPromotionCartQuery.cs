using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetPromotionCart;

public sealed record GetPromotionCartQuery(
    Guid ActorUserId,
    Guid CustomerId,
    Guid StoreId,
    Guid CartId,
    string CartRowVersion,
    string BearerToken,
    bool IgnoreCartRowVersion = false,
    bool AllowPriceMetadataDrift = false,
    bool AllowIncompletePricing = false) : IQuery<PromotionCartSnapshot>;
