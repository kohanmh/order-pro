namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class DiscountAudiencePolicy
{
    public static bool Matches(DiscountCandidate candidate, DiscountAudience audience) =>
        CustomerMatches(candidate, audience)
        && (candidate.CustomerCategoryIds.Count == 0 || audience.CustomerCategoryIds.Overlaps(candidate.CustomerCategoryIds))
        && (candidate.StoreCategoryIds.Count == 0 || audience.StoreCategoryIds.Overlaps(candidate.StoreCategoryIds));

    private static bool CustomerMatches(DiscountCandidate candidate, DiscountAudience audience)
    {
        if (candidate.AudienceEvaluated)
        {
            return !candidate.HasCustomerRestrictions
                || candidate.CustomerMatched && audience.CustomerId.HasValue;
        }

        return candidate.CustomerIds.Count == 0
            || audience.CustomerId.HasValue && candidate.CustomerIds.Contains(audience.CustomerId.Value);
    }
}
