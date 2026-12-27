using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class VolumeSuggestedTierPolicyTests
{
    private static readonly DateTime At = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Suggested_tier_is_the_cheapest_additional_purchase_not_the_next_order()
    {
        var oil = Guid.NewGuid();
        var paste = Guid.NewGuid();
        Result<Discount> created = Discount.Create(
            "mixed",
            "MIXED",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            5m,
            0,
            0,
            0,
            false,
            false,
            1,
            0,
            null,
            null,
            At);
        Assert.True(created.IsSuccess);
        Discount scheme = created.Value;
        Assert.True(scheme.ReplaceTiers(
        [
            VolumeTierFixtures.Percent(scheme.Id, 2m, null, 5m, 2, VolumeCalculationBasis.Carton, oil),
            VolumeTierFixtures.Percent(scheme.Id, 3m, null, 4m, 3, VolumeCalculationBasis.Unit, paste)
        ]).IsSuccess);

        LadderProgress progress = VolumeIndependentProgressPolicy.Summarize(
            VolumeTierFixtures.Candidate(scheme),
            [
                new DiscountLine(Guid.NewGuid(), oil, null, 1, 40_000_000, 12, new HashSet<Guid>()),
                new DiscountLine(Guid.NewGuid(), paste, null, 1, 2_000_000, 1, new HashSet<Guid>())
            ])!;

        Assert.False(progress.IsActive);
        Assert.Equal("4٪", progress.TargetReward);
        Assert.Equal(2, progress.RemainingQuantity);
    }

    [Fact]
    public void Winner_stays_the_highest_eligible_tier_when_a_lower_tier_is_also_eligible()
    {
        var product = Guid.NewGuid();
        Result<Discount> created = Discount.Create(
            "order",
            "ORDER",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            2m,
            0,
            0,
            0,
            false,
            false,
            1,
            0,
            null,
            null,
            At);
        Assert.True(created.IsSuccess);
        Discount scheme = created.Value;
        Assert.True(scheme.ReplaceTiers(
        [
            VolumeTierFixtures.Percent(scheme.Id, 2m, null, 8m, 1, VolumeCalculationBasis.Unit, product),
            VolumeTierFixtures.Percent(scheme.Id, 4m, null, 3m, 2, VolumeCalculationBasis.Unit, product)
        ]).IsSuccess);

        IReadOnlyList<VolumeTierProgressView> tiers = VolumeIndependentProgressPolicy.Evaluate(
            VolumeTierFixtures.Candidate(scheme),
            [new DiscountLine(Guid.NewGuid(), product, null, 4, 1_000, 1, new HashSet<Guid>())]);

        VolumeTierProgressView winner = Assert.Single(tiers, tier => tier.IsSelected);
        Assert.Equal(2, winner.TierOrder);
        Assert.Equal("3٪", winner.RewardText);
    }
}
