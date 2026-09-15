using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAdminPromotions;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAdminPromotion;

public sealed record GetAdminPromotionQuery(Guid Id) : IQuery<PromotionAdminResponse>;
