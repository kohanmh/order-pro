using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class IndependentVolumeTierTests
{
    private static readonly DateTime At = new(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid ProductA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1");
    private static readonly Guid ProductB = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2");
    private static readonly Guid ProductC = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3");
    private static readonly Guid ProductD = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa4");
    private static readonly Guid ProductE = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa5");
    private static readonly Guid Outside = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa6");

    [Fact]
    public void Four_mixed_tiers_select_the_highest_eligible_order()
    {
        Discount discount = MixedScheme();
        DiscountEvaluation onlyFirst = Evaluate(discount, [Line(ProductA, 6, 1_000_000, 12), Line(ProductB, 6, 1_000_000, 12)]);
        Assert.Equal(240_000, onlyFirst.DiscountMinorUnits);

        DiscountLine productA = Line(ProductA, 6, 1_000_000);
        DiscountLine productB = Line(ProductB, 6, 9_000_000);
        DiscountEvaluation firstAndThird = Evaluate(discount, [productA, productB]);
        Assert.Equal(3_000_000, firstAndThird.DiscountMinorUnits);
        Assert.DoesNotContain(
            Assert.Single(firstAndThird.Applied).Allocations,
            item => item.ItemId == productA.ItemId && item.AmountMinorUnits > 0);

        DiscountEvaluation giftWins = Evaluate(
            discount,
            [
                Line(ProductA, 60, 10, 12),
                Line(ProductD, 60, 10, 12),
                Line(ProductE, 1, 10, 12)
            ]);
        Assert.Equal(0, giftWins.DiscountMinorUnits);
        Assert.Equal(nameof(VolumeTierRewardKind.GiftChoice), Assert.Single(giftWins.VolumeRewards).RewardKind);
    }

    [Theory]
    [InlineData(11, 0)]
    [InlineData(12, 360)]
    [InlineData(13, 390)]
    public void Unit_basis_uses_inclusive_minimum(int quantity, long expected)
    {
        Discount discount = Scheme();
        var product = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            Tier(discount.Id, 1, VolumeCalculationBasis.Unit, 12, null, VolumeTierRewardKind.Percent, 3, null, [product])
        ]).IsSuccess);
        Assert.Equal(expected, Evaluate(discount, [Line(product, quantity, 1_000)]).DiscountMinorUnits);
    }

    [Fact]
    public void Outside_products_do_not_count_toward_the_unit_tier()
    {
        Discount discount = Scheme();
        Assert.True(discount.ReplaceTiers([
            Tier(discount.Id, 1, VolumeCalculationBasis.Unit, 12, null, VolumeTierRewardKind.Percent, 3, null, [ProductA, ProductB])
        ]).IsSuccess);
        Assert.Equal(0, Evaluate(discount, [Line(ProductA, 6, 1_000), Line(Outside, 6, 1_000)]).DiscountMinorUnits);
        Assert.Equal(360, Evaluate(discount, [Line(ProductA, 6, 1_000), Line(ProductB, 6, 1_000)]).DiscountMinorUnits);
    }

    [Fact]
    public void Carton_shares_sum_without_rounding_each_product()
    {
        Discount discount = Scheme();
        Assert.True(discount.ReplaceTiers([
            Tier(discount.Id, 1, VolumeCalculationBasis.Carton, 1m, null, VolumeTierRewardKind.Percent, 10, null, [ProductA, ProductB])
        ]).IsSuccess);
        Assert.Equal(0, Evaluate(discount, [Line(ProductA, 6, 1_000, 12)]).DiscountMinorUnits);
        Assert.Equal(1_800, Evaluate(discount, [Line(ProductA, 6, 1_000, 12), Line(ProductB, 12, 1_000, 24)]).DiscountMinorUnits);
    }

    [Fact]
    public void Amount_basis_uses_inclusive_rial_boundary()
    {
        Discount discount = Scheme();
        Assert.True(discount.ReplaceTiers([
            Tier(discount.Id, 1, VolumeCalculationBasis.Amount, 50_000_000, null, VolumeTierRewardKind.FixedAmount, null, 3_000_000, [ProductA])
        ]).IsSuccess);
        Assert.Equal(0, Evaluate(discount, [Line(ProductA, 1, 49_999_999)]).DiscountMinorUnits);
        Assert.Equal(3_000_000, Evaluate(discount, [Line(ProductA, 1, 50_000_000)]).DiscountMinorUnits);
        Assert.Equal(3_000_000, Evaluate(discount, [Line(ProductA, 1, 50_000_001)]).DiscountMinorUnits);
    }

    [Fact]
    public void Unavailable_gift_tier_does_not_fall_back()
    {
        Discount discount = MixedScheme();
        DiscountEvaluation evaluation = Evaluate(
            discount,
            [Line(ProductA, 60, 10, 12), Line(ProductD, 60, 10, 12), Line(ProductE, 12, 10, 12)]);
        Assert.Equal(0, evaluation.DiscountMinorUnits);
        Assert.Equal(4, discount.Tiers.Single(tier => tier.Id == Assert.Single(evaluation.VolumeRewards).TierId).TierOrder);
    }

    [Fact]
    public void Empty_tier_products_are_rejected_for_active_volume()
    {
        Discount discount = Scheme();
        DiscountTier tier = DiscountTier.Create(
            discount.Id, 12, null, VolumeTierRewardKind.Percent, 2, null, [], 1, VolumeCalculationBasis.Unit, []).Value;
        Assert.True(discount.ReplaceTiers([tier]).IsFailure);
        Assert.Empty(discount.Tiers);
    }

    private static Discount MixedScheme()
    {
        Discount discount = Scheme();
        DiscountTierGiftOption gift = DiscountTierGiftOption.Create(Guid.NewGuid(), 0, [(ProductE, 1, "Piece")]).Value;
        Assert.True(discount.ReplaceTiers([
            Tier(discount.Id, 1, VolumeCalculationBasis.Unit, 12, null, VolumeTierRewardKind.Percent, 2, null, [ProductA, ProductB]),
            Tier(discount.Id, 2, VolumeCalculationBasis.Carton, 3, null, VolumeTierRewardKind.Percent, 5, null, [ProductA, ProductB, ProductC]),
            Tier(discount.Id, 3, VolumeCalculationBasis.Amount, 50_000_000, null, VolumeTierRewardKind.FixedAmount, null, 3_000_000, [ProductB, ProductC, ProductD]),
            DiscountTier.Create(discount.Id, 10, null, VolumeTierRewardKind.GiftChoice, null, null, [gift], 4, VolumeCalculationBasis.Carton, [ProductA, ProductD, ProductE]).Value
        ]).IsSuccess);
        return discount;
    }

    private static DiscountTier Tier(
        Guid discountId,
        int order,
        VolumeCalculationBasis basis,
        decimal min,
        decimal? max,
        VolumeTierRewardKind kind,
        decimal? percent,
        decimal? fixedAmount,
        Guid[] products) =>
        DiscountTier.Create(discountId, min, max, kind, percent, fixedAmount, [], order, basis, products).Value;

    private static Discount Scheme()
    {
        Discount discount = Discount.Create("volume", "VOL", DiscountCategory.Volume, PromotionValueKind.Percent, 0, 0, 0, 0, false, false, 1, 0, null, null, At).Value;
        discount.ConfigureMethodAndUnit(null, DiscountQuantityUnit.Piece);
        return discount;
    }

    private static DiscountLine Line(Guid productId, int quantity, long unitPrice, int pieces = 1) =>
        new(Guid.NewGuid(), productId, Guid.NewGuid(), quantity, unitPrice, pieces, new HashSet<Guid>());

    private static DiscountEvaluation Evaluate(Discount discount, IReadOnlyList<DiscountLine> lines)
    {
        var candidate = new DiscountCandidate(
            discount,
            discount.VolumeProductIds(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            discount.Tiers.ToArray());
        return DiscountEngine.Evaluate(lines, new DiscountAudience(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []), [candidate], At).Value;
    }
}
