using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetDiscountHints;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetDetailedDiscountHints;

public sealed record GetDetailedDiscountHintsQuery(QuoteDiscountsInput Input)
    : IQuery<IReadOnlyList<DiscountHintResponse>>;
