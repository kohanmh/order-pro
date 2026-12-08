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
        Discount discount = Scheme(DiscountQuantityUnit.Carton);
        DiscountTier percent = DiscountTier.CreatePercent(discount.Id, 5m, null, 3m).Value;
        DiscountTier gift = GiftTier(discount.Id, 10m);
        Assert.True(discount.ReplaceTiers([percent, gift]).IsSuccess);

        DiscountEvaluation evaluation = Evaluate(discount, Share(cartons));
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
        Discount discount = Scheme(DiscountQuantityUnit.Carton);
        Assert.True(discount.ReplaceTiers([
            DiscountTier.CreatePercent(discount.Id, 5m, null, 3m).Value,
            GiftTier(discount.Id, 10m)
        ]).IsSuccess);

        DiscountEvaluation evaluation = Evaluate(discount, Share(10));
        Assert.Equal(0, evaluation.DiscountMinorUnits);
        Assert.Equal(nameof(VolumeTierRewardKind.GiftChoice), Assert.Single(evaluation.VolumeRewards).RewardKind);
    }

    [Fact]
    public void Fixed_rial_reward_splits_across_eligible_bases()
    {
        Discount discount = Scheme(DiscountQuantityUnit.Piece);
        Assert.True(discount.ReplaceTiers([
            DiscountTier.CreateFixed(discount.Id, 1m, null, 100_000m).Value
        ]).IsSuccess);

        DiscountLine large = Line(1, 600_000);
        DiscountLine small = Line(1, 400_000);
        DiscountEvaluation evaluation = Evaluate(discount, [large, small]);
        Assert.Equal(100_000, evaluation.DiscountMinorUnits);
        Assert.Equal(60_000, Assert.Single(Assert.Single(evaluation.Applied).Allocations, x => x.ItemId == large.ItemId).AmountMinorUnits);
        Assert.Equal(40_000, Assert.Single(Assert.Single(evaluation.Applied).Allocations, x => x.ItemId == small.ItemId).AmountMinorUnits);
    }

    [Fact]
    public void Explicit_ceiling_and_gap_award_nothing()
    {
        Discount discount = Scheme(DiscountQuantityUnit.Piece);
        Assert.True(discount.ReplaceTiers([
            DiscountTier.CreatePercent(discount.Id, 5m, 7m, 3m).Value,
            DiscountTier.CreatePercent(discount.Id, 10m, null, 8m).Value
        ]).IsSuccess);

        Assert.Equal(0, Evaluate(discount, [Line(8, 1_000)]).DiscountMinorUnits);
        Assert.Equal(210, Evaluate(discount, [Line(7, 1_000)]).DiscountMinorUnits);
        Assert.Equal(800, Evaluate(discount, [Line(10, 1_000)]).DiscountMinorUnits);
    }

    [Fact]
    public void Rial_basis_uses_net_eligible_amount()
    {
        Discount discount = Scheme(DiscountQuantityUnit.Rial);
        Assert.True(discount.ReplaceTiers([
            DiscountTier.CreatePercent(discount.Id, 1_000m, null, 10m).Value
        ]).IsSuccess);

        Assert.Equal(0, Evaluate(discount, [Line(2, 400)]).DiscountMinorUnits);
        Assert.Equal(100, Evaluate(discount, [Line(2, 500)]).DiscountMinorUnits);
    }

    [Fact]
    public void Duplicate_threshold_is_rejected()
    {
        Discount discount = Scheme(DiscountQuantityUnit.Piece);
        DiscountTier first = DiscountTier.CreatePercent(discount.Id, 5m, null, 3m).Value;
        DiscountTier second = DiscountTier.CreatePercent(discount.Id, 5m, 9m, 4m).Value;
        Assert.True(discount.ReplaceTiers([first, second]).IsFailure);
    }

    private static DiscountTier GiftTier(Guid discountId, decimal from)
    {
        DiscountTierGiftOption first = DiscountTierGiftOption.Create(
            Guid.NewGuid(),
            0,
            [(Guid.NewGuid(), 2, "Piece")]).Value;
        DiscountTierGiftOption second = DiscountTierGiftOption.Create(
            Guid.NewGuid(),
            1,
            [(Guid.NewGuid(), 1, "Piece"), (Guid.NewGuid(), 3, "Piece")]).Value;
        return DiscountTier.CreateGift(discountId, from, null, [first, second]).Value;
    }

    private static Discount Scheme(DiscountQuantityUnit unit)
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
        discount.ConfigureMethodAndUnit(null, unit);
        return discount;
    }

    private static DiscountLine Line(int quantity, long unitPrice) =>
        new(Guid.NewGuid(), Guid.NewGuid(), null, quantity, unitPrice, 1, new HashSet<Guid>());

    private static DiscountLine[] Share(double cartons)
    {
        int pieces = (int)decimal.Round((decimal)cartons * 100m, 0);
        return [new DiscountLine(Guid.NewGuid(), Guid.NewGuid(), null, pieces, 10, 100, new HashSet<Guid>())];
    }

    private static DiscountEvaluation Evaluate(Discount discount, IReadOnlyList<DiscountLine> lines)
    {
        var candidate = new DiscountCandidate(
            discount,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            discount.Tiers.ToArray());
        return DiscountEngine.Evaluate(
            lines,
            new DiscountAudience(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []),
            [candidate],
            At).Value;
    }
}
