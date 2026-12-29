using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;

internal static class DiscountQuoteSizeGuard
{
    public static string? ValidateAlternatives(IReadOnlyList<DiscountQuoteAlternative>? alternatives)
    {
        IReadOnlyList<DiscountQuoteAlternative> items = alternatives ?? [];
        if (items.Count == 0)
        {
            return DiscountQuoteSizeReasons.EmptyAlternatives;
        }

        if (items.Count > DiscountQuoteLimits.MaxAlternatives)
        {
            return DiscountQuoteSizeReasons.TooManyAlternatives;
        }

        var keys = new HashSet<Guid>(items.Count);
        foreach (DiscountQuoteAlternative alternative in items)
        {
            if (alternative.Key == Guid.Empty)
            {
                return DiscountQuoteSizeReasons.EmptyAlternativeKey;
            }

            if (!keys.Add(alternative.Key))
            {
                return DiscountQuoteSizeReasons.DuplicateAlternativeKey;
            }

            string? quoteReason = ValidateQuote(alternative.Quote);
            if (quoteReason is not null)
            {
                return quoteReason;
            }
        }

        return null;
    }

    public static string? ValidateQuote(QuoteDiscountsInput? quote)
    {
        IReadOnlyList<QuoteDiscountLine> lines = quote?.Lines ?? [];
        IReadOnlyList<string> coupons = quote?.CouponCodes ?? [];
        if (lines.Count == 0)
        {
            return DiscountQuoteSizeReasons.EmptyLines;
        }

        if (lines.Count > DiscountQuoteLimits.MaxLinesPerCart)
        {
            return DiscountQuoteSizeReasons.TooManyLines;
        }

        if (coupons.Count > DiscountQuoteLimits.MaxCoupons)
        {
            return DiscountQuoteSizeReasons.TooManyCoupons;
        }

        return null;
    }
}
