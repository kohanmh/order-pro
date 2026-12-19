using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountAudiencePolicyTests
{
    [Fact]
    public void Evaluated_targeted_scheme_matches_only_the_current_customer()
    {
        var customerId = Guid.NewGuid();
        var empty = new HashSet<Guid>();
        DiscountCandidate candidate = Candidate() with
        {
            AudienceEvaluated = true,
            HasCustomerRestrictions = true,
            CustomerMatched = true,
            CustomerIds = new HashSet<Guid> { customerId }
        };

        Assert.True(DiscountAudiencePolicy.Matches(
            candidate,
            new DiscountAudience(customerId, empty, empty, null, [])));
        Assert.False(DiscountAudiencePolicy.Matches(
            candidate with { CustomerMatched = false, CustomerIds = empty },
            new DiscountAudience(customerId, empty, empty, null, [])));
    }

    [Fact]
    public void Evaluated_public_scheme_does_not_require_customer_rows()
    {
        var empty = new HashSet<Guid>();
        DiscountCandidate candidate = Candidate() with
        {
            AudienceEvaluated = true,
            HasCustomerRestrictions = false,
            CustomerMatched = false
        };

        Assert.True(DiscountAudiencePolicy.Matches(
            candidate,
            new DiscountAudience(Guid.NewGuid(), empty, empty, null, [])));
    }

    private static DiscountCandidate Candidate()
    {
        var scheme = Discount.Rehydrate(
            Guid.NewGuid(),
            "public",
            "CODE",
            false,
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            10m,
            0m,
            0m,
            null,
            DiscountQuantityUnit.Carton,
            1,
            false,
            true,
            null,
            null,
            1,
            0,
            0,
            0,
            0,
            0,
            0,
            [],
            null,
            null);
        return new DiscountCandidate(
            scheme,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            Array.Empty<DiscountTier>());
    }
}
