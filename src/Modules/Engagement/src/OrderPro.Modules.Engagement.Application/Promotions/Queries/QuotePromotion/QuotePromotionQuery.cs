using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.QuotePromotion;

public sealed record QuotePromotionQuery(
    string Code,
    decimal Subtotal,
    DateTime? AtUtc) : IQuery<PromotionQuoteResponse>;

public sealed record PromotionQuoteResponse(
    Guid PromotionId,
    string Code,
    decimal DiscountAmount,
    bool Eligible,
    string Reason);
