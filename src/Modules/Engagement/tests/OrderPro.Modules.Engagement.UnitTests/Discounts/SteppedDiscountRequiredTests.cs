using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class SteppedDiscountRequiredTests
{
    private static readonly Guid Paste = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Oil = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Pasta = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid Sauce = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid Tuna = Guid.Parse("55555555-5555-5555-5555-555555555555");

    [Fact]
    public void Required_product_without_bounds_and_absent_rejects_tier()
    {
        DiscountTier tier = Tier(
            [new DiscountTierProductCondition(Paste, IsRequired: true)]);
        VolumeTierEligibility evaluation = VolumeTierEligibilityEvaluator.Evaluate(Guid.NewGuid(), tier, []);
        Assert.False(evaluation.IsEligible);
        Assert.Contains("RequiredProductMissing", evaluation.ReasonCodes);
    }

    [Fact]
    public void Required_product_without_bounds_qualifies_with_one_unit()
    {
        DiscountTier tier = Tier(
            [new DiscountTierProductCondition(Paste, IsRequired: true)]);
        VolumeTierEligibility evaluation = VolumeTierEligibilityEvaluator.Evaluate(
            Guid.NewGuid(),
            tier,
            [Line(Paste, 1)]);
        Assert.True(evaluation.IsEligible);
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(12, true)]
    [InlineData(13, false)]
    public void Required_product_quantity_bounds_are_inclusive(int quantity, bool eligible)
    {
        DiscountTier tier = Tier(
            [new DiscountTierProductCondition(Paste, 6, 12, true)]);
        VolumeTierEligibility evaluation = VolumeTierEligibilityEvaluator.Evaluate(
            Guid.NewGuid(),
            tier,
            [Line(Paste, quantity)]);
        Assert.Equal(eligible, evaluation.IsEligible);
    }

    [Fact]
    public void Exact_required_quantity_rejects_one_above()
    {
        DiscountTier tier = Tier(
            [new DiscountTierProductCondition(Paste, 6, 6, true)]);
        Assert.False(VolumeTierEligibilityEvaluator.Evaluate(Guid.NewGuid(), tier, [Line(Paste, 7)]).IsEligible);
    }

    [Fact]
    public void Optional_absent_product_does_not_block_tier()
    {
        DiscountTier tier = Tier(
            [
                new DiscountTierProductCondition(Paste, IsRequired: true),
                new DiscountTierProductCondition(Oil, 6, 12, false)
            ],
            minQuantity: 1);
        Assert.True(VolumeTierEligibilityEvaluator.Evaluate(Guid.NewGuid(), tier, [Line(Paste, 1)]).IsEligible);
    }

    [Fact]
    public void Optional_product_outside_bounds_is_excluded_from_totals()
    {
        DiscountTier tier = Tier(
            [
                new DiscountTierProductCondition(Paste, IsRequired: true),
                new DiscountTierProductCondition(Oil, 6, 12, false)
            ],
            minQuantity: 1);
        VolumeTierEligibility below = VolumeTierEligibilityEvaluator.Evaluate(
            Guid.NewGuid(),
            tier,
            [Line(Paste, 1), Line(Oil, 5)]);
        VolumeTierEligibility above = VolumeTierEligibilityEvaluator.Evaluate(
            Guid.NewGuid(),
            tier,
            [Line(Paste, 1), Line(Oil, 13)]);
        Assert.True(below.IsEligible);
        Assert.Equal(1, below.TotalQuantity);
        Assert.True(above.IsEligible);
        Assert.Equal(1, above.TotalQuantity);
        Assert.DoesNotContain(Oil, above.QualifiedProductIds);
    }

    [Fact]
    public void Same_product_lines_are_aggregated_and_counted_once()
    {
        DiscountTier tier = Tier(
            [new DiscountTierProductCondition(Paste, IsRequired: true)],
            minQuantity: 12,
            minDistinct: 1);
        VolumeTierEligibility evaluation = VolumeTierEligibilityEvaluator.Evaluate(
            Guid.NewGuid(),
            tier,
            [Line(Paste, 5), Line(Paste, 7)]);
        Assert.True(evaluation.IsEligible);
        Assert.Equal(12, evaluation.TotalQuantity);
        Assert.Equal(1, evaluation.DistinctProductCount);
    }

    [Fact]
    public void Reference_combo_like_tier_matches_required_totals_and_reward()
    {
        DiscountTier tier = DiscountTier.Create(
            Guid.NewGuid(),
            1,
            VolumeTierRewardKind.Percent,
            7m,
            null,
            [],
            [
                new DiscountTierProductCondition(Paste, 12, 48, true),
                new DiscountTierProductCondition(Oil, 6, null, true),
                new DiscountTierProductCondition(Pasta, 10, null, false),
                new DiscountTierProductCondition(Sauce, 6, null, false),
                new DiscountTierProductCondition(Tuna)
            ],
            50,
            200,
            3.5m,
            10m,
            100_000_000,
            null,
            3,
            5).Value;
        DiscountLine[] lines =
        [
            Line(Paste, 24, 2_000_000, 12),
            Line(Oil, 12, 3_500_000, 6),
            Line(Pasta, 20, 1_000_000, 20)
        ];
        VolumeTierEligibility evaluation = VolumeTierEligibilityEvaluator.Evaluate(Guid.NewGuid(), tier, lines);
        Assert.Equal(56, evaluation.TotalQuantity);
        Assert.Equal(5m, evaluation.TotalCartons);
        Assert.Equal(110_000_000, evaluation.TotalAmount);
        Assert.Equal(3, evaluation.DistinctProductCount);
        Assert.True(evaluation.RequiredProductsSatisfied);
        Assert.True(evaluation.IsEligible);

        Discount discount = Discount.Create(
            "step",
            "STEP",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            0,
            0,
            0,
            0,
            false,
            false,
            1,
            0,
            null,
            null,
            DateTime.UtcNow).Value;
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);
        DiscountCandidate candidate = VolumeTierFixtures.Candidate(discount);
        DiscountEvaluation result = DiscountEngine.Evaluate(
            lines,
            new DiscountAudience(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []),
            [candidate],
            DateTime.UtcNow).Value;
        Assert.Equal(7_700_000, result.DiscountMinorUnits);
        Assert.Equal(102_300_000, result.TotalMinorUnits);
    }

    [Fact]
    public void Reward_scope_changes_reward_base_without_changing_qualification()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        DiscountTier qualified = DiscountTier.Create(
            Guid.NewGuid(),
            1,
            VolumeTierRewardKind.Percent,
            10m,
            null,
            [],
            [
                new DiscountTierProductCondition(a, IsRequired: true),
                new DiscountTierProductCondition(b, IsRequired: true),
                new DiscountTierProductCondition(c, 10, null, false)
            ],
            rewardScope: VolumeRewardScope.QualifiedProducts).Value;
        DiscountTier present = DiscountTier.Create(
            Guid.NewGuid(),
            1,
            VolumeTierRewardKind.Percent,
            10m,
            null,
            [],
            [
                new DiscountTierProductCondition(a, IsRequired: true),
                new DiscountTierProductCondition(b, IsRequired: true),
                new DiscountTierProductCondition(c, 10, null, false)
            ],
            rewardScope: VolumeRewardScope.AllPresentTierProducts).Value;
        DiscountLine[] lines =
        [
            Line(a, 1, 100_000),
            Line(b, 1, 200_000),
            Line(c, 1, 50_000)
        ];
        VolumeTierEligibility qualifiedEval = VolumeTierEligibilityEvaluator.Evaluate(Guid.NewGuid(), qualified, lines);
        VolumeTierEligibility presentEval = VolumeTierEligibilityEvaluator.Evaluate(Guid.NewGuid(), present, lines);
        Assert.Equal(300_000, qualifiedEval.TotalAmount);
        Assert.Equal(300_000, presentEval.TotalAmount);
        Assert.Equal(2, qualifiedEval.RewardLineIds.Count);
        Assert.Equal(3, presentEval.RewardLineIds.Count);
    }

    [Fact]
    public void Highest_tier_order_wins_even_when_percent_is_lower()
    {
        var product = Guid.NewGuid();
        Discount discount = Discount.Create(
            "ladder",
            "LAD",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            0,
            0,
            0,
            0,
            false,
            false,
            1,
            0,
            null,
            null,
            DateTime.UtcNow).Value;
        DiscountTier lower = VolumeTierFixtures.Percent(discount.Id, 1, null, 20m, 1, VolumeCalculationBasis.Unit, product);
        DiscountTier higher = VolumeTierFixtures.Percent(discount.Id, 5, null, 5m, 2, VolumeCalculationBasis.Unit, product);
        Assert.True(discount.ReplaceTiers([lower, higher]).IsSuccess);
        DiscountEvaluation result = DiscountEngine.Evaluate(
            [Line(product, 5, 10_000)],
            new DiscountAudience(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []),
            [VolumeTierFixtures.Candidate(discount)],
            DateTime.UtcNow).Value;
        Assert.Equal(2_500, result.DiscountMinorUnits);
    }

    private static DiscountTier Tier(
        DiscountTierProductCondition[] products,
        int? minQuantity = null,
        int? minDistinct = null) =>
        DiscountTier.Create(
            Guid.NewGuid(),
            1,
            VolumeTierRewardKind.Percent,
            10m,
            null,
            [],
            products,
            minQuantity,
            minDistinctProducts: minDistinct).Value;

    private static DiscountLine Line(Guid productId, int quantity, long unitPrice = 1000, int pieces = 1) =>
        new(Guid.NewGuid(), productId, Guid.NewGuid(), quantity, unitPrice, pieces, new HashSet<Guid>());
}
