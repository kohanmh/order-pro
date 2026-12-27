namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class DiscountProductScopePolicy
{
    public static bool Matches(
        DiscountCandidate candidate,
        Guid productId,
        IReadOnlySet<Guid> categoryIds)
    {
        if (candidate.Scheme.Category == DiscountCategory.Volume)
        {
            return candidate.Tiers.Any(tier => tier.ProductIds.Contains(productId));
        }

        if (candidate.ProductIds.Count == 0)
        {
            return true;
        }

        return candidate.ProductIds.Contains(productId)
            && (candidate.CategoryIds.Count == 0 || categoryIds.Overlaps(candidate.CategoryIds));
    }
}
