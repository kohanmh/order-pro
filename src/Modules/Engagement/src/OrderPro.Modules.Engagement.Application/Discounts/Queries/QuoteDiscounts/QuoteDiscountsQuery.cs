using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;

public sealed record QuoteDiscountsQuery(QuoteDiscountsInput Quote) : IQuery<DiscountQuoteResponse>;
