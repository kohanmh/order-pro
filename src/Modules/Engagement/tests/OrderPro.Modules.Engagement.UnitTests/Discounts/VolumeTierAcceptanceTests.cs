using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class VolumeTierAcceptanceTests
{
    private static readonly DateTime At = new(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(4.99, 0)]
    [InlineData(5, 3)]
    [InlineData(9.99, 3)]
    [InlineData(10, 0)]
    public void Carton_ladder_keeps_the_highest_open_tier(double cartons, int expectedPercent)
    {
        Discount discount = Scheme();
        var product = Guid.NewGuid();
        DiscountTier percent = VolumeTierFixtures.Percent(discount.Id, 5m, null, 3m, 1, VolumeCalculationBasis.Carton, product);
        DiscountTier gift = GiftTier(discount.Id, 10m, 2, product);
        Assert.True(discount.ReplaceTiers([percent, gift]).IsSuccess);

        DiscountEvaluation evaluation = Evaluate(discount, Share(product, cartons));
        if (expectedPercent == 0 && cartons >= 10)
        {
            Assert.Equal(0, evaluation.DiscountMinorUnits);
            VolumeRewardDecision reward = Assert.Single(evaluation.VolumeRewards);
            Assert.Equal(gift.Id, reward.TierId);
            Assert.Equal(nameof(VolumeTierRewardKind.GiftChoice), reward.RewardKind);
            Assert.Equal(2, reward.GiftOptions.Count);
            return;
        }

        Assert.Empty(evaluation.VolumeRewards);
        long total = evaluation.SubtotalMinorUnits;
        long expected = (long)decimal.Round(total * expectedPercent / 100m, 0, MidpointRounding.AwayFromZero);
        Assert.Equal(expected, evaluation.DiscountMinorUnits);
    }

    [Fact]
    public void Unavailable_gift_does_not_fall_back_to_the_lower_percent()
    {
        Discount discount = Scheme();
        var product = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 5m, null, 3m, 1, VolumeCalculationBasis.Carton, product),
            GiftTier(discount.Id, 10m, 2, product)
        ]).IsSuccess);

        DiscountEvaluation evaluation = Evaluate(discount, Share(product, 10));
        Assert.Equal(0, evaluation.DiscountMinorUnits);
        Assert.Equal(nameof(VolumeTierRewardKind.GiftChoice), Assert.Single(evaluation.VolumeRewards).RewardKind);
    }

    [Fact]
    public void Fixed_rial_reward_splits_across_eligible_bases()
    {
        Discount discount = Scheme();
        var largeProduct = Guid.NewGuid();
        var smallProduct = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Fixed(discount.Id, 1m, null, 100_000m, 1, VolumeCalculationBasis.Unit, largeProduct, smallProduct)
        ]).IsSuccess);

        DiscountLine large = Line(largeProduct, 1, 600_000);
        DiscountLine small = Line(smallProduct, 1, 400_000);
        DiscountEvaluation evaluation = Evaluate(discount, [large, small]);
        Assert.Equal(100_000, evaluation.DiscountMinorUnits);
        Assert.Equal(60_000, Assert.Single(Assert.Single(evaluation.Applied).Allocations, x => x.ItemId == large.ItemId).AmountMinorUnits);
        Assert.Equal(40_000, Assert.Single(Assert.Single(evaluation.Applied).Allocations, x => x.ItemId == small.ItemId).AmountMinorUnits);
    }

    [Fact]
    public void Explicit_ceiling_and_gap_award_nothing()
    {
        Discount discount = Scheme();
        var product = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 5m, 7m, 3m, 1, VolumeCalculationBasis.Unit, product),
            VolumeTierFixtures.Percent(discount.Id, 10m, null, 8m, 2, VolumeCalculationBasis.Unit, product)
        ]).IsSuccess);

        Assert.Equal(0, Evaluate(discount, [Line(product, 8, 1_000)]).DiscountMinorUnits);
        Assert.Equal(210, Evaluate(discount, [Line(product, 7, 1_000)]).DiscountMinorUnits);
        Assert.Equal(800, Evaluate(discount, [Line(product, 10, 1_000)]).DiscountMinorUnits);
    }

    [Fact]
    public void Rial_basis_uses_net_eligible_amount()
    {
        Discount discount = Scheme();
        var product = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 1_000m, null, 10m, 1, VolumeCalculationBasis.Amount, product)
        ]).IsSuccess);

        Assert.Equal(0, Evaluate(discount, [Line(product, 2, 400)]).DiscountMinorUnits);
        Assert.Equal(100, Evaluate(discount, [Line(product, 2, 500)]).DiscountMinorUnits);
    }

    [Fact]
    public void Duplicate_threshold_is_allowed_when_tier_order_differs()
    {
        Discount discount = Scheme();
        var product = Guid.NewGuid();
        DiscountTier first = VolumeTierFixtures.Percent(discount.Id, 5m, null, 3m, 1, VolumeCalculationBasis.Unit, product);
        DiscountTier second = VolumeTierFixtures.Percent(discount.Id, 5m, 9m, 4m, 2, VolumeCalculationBasis.Unit, product);
        Assert.True(discount.ReplaceTiers([first, second]).IsSuccess);
        Assert.Equal(2, discount.Tiers.Select(tier => tier.TierOrder).Distinct().Count());
    }

    [Fact]
    public void Duplicate_tier_order_is_rejected()
    {
        Discount discount = Scheme();
        Result<DiscountTier> first = DiscountTier.Create(
            discount.Id, 5m, null, VolumeTierRewardKind.Percent, 3m, null, [], 1, VolumeCalculationBasis.Unit, [Guid.NewGuid()]);
        Result<DiscountTier> second = DiscountTier.Create(
            discount.Id, 8m, null, VolumeTierRewardKind.Percent, 4m, null, [], 1, VolumeCalculationBasis.Unit, [Guid.NewGuid()]);
        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.True(discount.ReplaceTiers([first.Value, second.Value]).IsFailure);
    }

    private static DiscountTier GiftTier(Guid discountId, decimal from, int order, Guid product)
    {
        DiscountTierGiftOption first = DiscountTierGiftOption.Create(
            Guid.NewGuid(),
            0,
            [(Guid.NewGuid(), 2, "Piece")]).Value;
        DiscountTierGiftOption second = DiscountTierGiftOption.Create(
            Guid.NewGuid(),
            1,
            [(Guid.NewGuid(), 1, "Piece"), (Guid.NewGuid(), 3, "Piece")]).Value;
        return DiscountTier.Create(
            discountId,
            from,
            null,
            VolumeTierRewardKind.GiftChoice,
            null,
            null,
            [first, second],
            order,
            VolumeCalculationBasis.Carton,
            [product]).Value;
    }

    private static Discount Scheme()
    {
        Discount discount = Discount.Create(
            "volume",
            "VOL",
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
            At).Value;
        discount.ConfigureMethodAndUnit(null, DiscountQuantityUnit.Piece);
        return discount;
    }

    private static DiscountLine Line(Guid productId, int quantity, long unitPrice) =>
        new(Guid.NewGuid(), productId, null, quantity, unitPrice, 1, new HashSet<Guid>());

    private static DiscountLine[] Share(Guid productId, double cartons)
    {
        int pieces = (int)decimal.Round((decimal)cartons * 100m, 0);
        return [new DiscountLine(Guid.NewGuid(), productId, null, pieces, 10, 100, new HashSet<Guid>())];
    }

    private static DiscountEvaluation Evaluate(Discount discount, IReadOnlyList<DiscountLine> lines) =>
        DiscountEngine.Evaluate(
            lines,
            new DiscountAudience(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []),
            [VolumeTierFixtures.Candidate(discount)],
            At).Value;
}
