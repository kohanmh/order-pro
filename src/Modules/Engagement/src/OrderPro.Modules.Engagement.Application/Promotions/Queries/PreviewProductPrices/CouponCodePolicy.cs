using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;

internal static class CouponCodePolicy
{
    internal static HashSet<string> Normalize(IReadOnlyList<string>? couponCodes) =>
        (couponCodes ?? [])
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(code => code.Trim().ToUpperInvariant())
            .ToHashSet(StringComparer.Ordinal);

    internal static bool IsAvailable(
        DiscountCandidate candidate,
        IReadOnlySet<string> couponCodes) =>
        !candidate.Scheme.RequiresCode
        || couponCodes.Contains(candidate.Scheme.Code.Trim().ToUpperInvariant());
}
