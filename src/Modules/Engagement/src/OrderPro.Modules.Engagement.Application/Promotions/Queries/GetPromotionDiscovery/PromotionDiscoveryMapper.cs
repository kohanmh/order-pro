using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotionDiscovery;

internal static class PromotionDiscoveryMapper
{
    public static PromotionDiscoveryResponse ToResponse(
        DiscountCandidate candidate,
        DateTime soonCutoff,
        LadderProgressResponse? progress = null,
        bool? endingSoonOverride = null)
    {
        Discount scheme = candidate.Scheme;
        bool endingSoon = endingSoonOverride
            ?? (scheme.EndsAtUtc.HasValue && scheme.EndsAtUtc <= soonCutoff);

        bool isPercent = scheme.ValueKind == PromotionValueKind.Percent;
        bool autoApply = !scheme.RequiresCode;

        return new PromotionDiscoveryResponse(
            scheme.Id,
            scheme.Name,
            scheme.Category.ToString(),
            DiscoveryText.Describe(scheme, candidate.Tiers),
            scheme.EndsAtUtc,
            endingSoon,
            progress,
            scheme.ValueKind.ToString(),
            scheme.Value,
            isPercent ? scheme.Value : 0m,
            isPercent ? 0m : scheme.Value,
            scheme.IsExclusive,
            scheme.MinimumCartAmount,
            scheme.MinimumQuantity,
            scheme.MaximumDiscountAmount,
            scheme.MaximumDiscountedQuantity,
            scheme.StartsAtUtc,
            autoApply,
            autoApply
                ? "Applies automatically at checkout when conditions are met."
                : "Requires a coupon code; does not auto-apply.",
            [.. candidate.ProductIds],
            [.. candidate.CategoryIds]);
    }
}
