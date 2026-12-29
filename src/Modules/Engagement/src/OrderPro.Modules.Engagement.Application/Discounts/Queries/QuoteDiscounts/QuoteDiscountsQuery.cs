using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;

public sealed record QuoteDiscountsQuery(QuoteDiscountsInput Quote) : IQuery<DiscountQuoteResponse>;

public sealed record DiscountQuoteAlternative(Guid Key, QuoteDiscountsInput Quote);

public sealed record DiscountQuoteAlternativeResponse(Guid Key, DiscountQuoteResponse Quote);

public sealed record QuoteDiscountAlternativesQuery(
    IReadOnlyList<DiscountQuoteAlternative> Alternatives,
    DateTime? EvaluationTimeUtc = null)
    : IQuery<IReadOnlyList<DiscountQuoteAlternativeResponse>>;
