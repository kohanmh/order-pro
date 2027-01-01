using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class VolumeTierDistinctProductTests
{
    private static readonly DateTime At = new(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid ProductA = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1");
    private static readonly Guid ProductB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb2");
    private static readonly Guid ProductC = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb3");
    private static readonly Guid ProductD = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb4");
    private static readonly Guid ProductE = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb5");
    private static readonly Guid ProductF = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb6");
    private static readonly Guid Outside = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb7");

    [Theory]
    [InlineData(null, null, 3, true)]
    [InlineData(4, null, 3, false)]
    [InlineData(4, null, 4, true)]
    [InlineData(4, null, 5, true)]
    [InlineData(null, 6, 6, true)]
    [InlineData(null, 6, 7, false)]
    [InlineData(4, 6, 3, false)]
    [InlineData(4, 6, 4, true)]
    [InlineData(4, 6, 5, true)]
    [InlineData(4, 6, 6, true)]
    [InlineData(4, 6, 7, false)]
    [InlineData(5, 5, 4, false)]
    [InlineData(5, 5, 5, true)]
    [InlineData(5, 5, 6, false)]
    public void Distinct_bounds_are_inclusive(int? min, int? max, int actual, bool expected)
    {
        DiscountLine[] lines = [.. Enumerable.Range(0, actual).Select(_ => Line(Guid.NewGuid(), 1))];
        DistinctProductEvaluation evaluation = DistinctProductConditionPolicy.Evaluate(lines, min, max);
        Assert.Equal(actual, evaluation.CurrentCount);
        Assert.Equal(expected, evaluation.IsSatisfied);
    }

    [Fact]
    public void Duplicate_rows_and_empty_ids_count_once_per_product()
    {
        DiscountLine[] lines =
        [
            Line(ProductA, 10),
            Line(ProductA, 20),
            Line(ProductB, 5),
            Line(ProductC, 8),
            Line(Guid.Empty, 4),
            Line(ProductD, 0)
        ];
        Assert.Equal(3, DistinctProductConditionPolicy.Count(lines));
    }

    [Fact]
    public void Empty_eligible_set_does_not_satisfy_an_open_maximum()
    {
        Discount discount = Scheme();
        DiscountTier tier = Percent(discount.Id, 10m, null, 5m, 1, VolumeCalculationBasis.Carton, [ProductA, ProductB, ProductC, ProductD, ProductE, ProductF], null, 6);
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);
        DiscountEvaluation evaluation = Evaluate(discount, []);
        Assert.Equal(0, evaluation.DiscountMinorUnits);
        Assert.Empty(evaluation.VolumeRewards);
    }

    [Theory]
    [InlineData(100, 1, false)]
    [InlineData(100, 3, false)]
    [InlineData(99, 4, false)]
    [InlineData(100, 4, true)]
    [InlineData(120, 6, true)]
    public void Unit_threshold_ands_with_minimum_distinct_products(int quantity, int distinct, bool expected)
    {
        Discount discount = Scheme();
        Guid[] products = [ProductA, ProductB, ProductC, ProductD, ProductE, ProductF];
        DiscountTier tier = Percent(discount.Id, 100m, null, 5m, 1, VolumeCalculationBasis.Unit, products, 4, null);
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);
        DiscountEvaluation evaluation = Evaluate(discount, Spread(products, distinct, quantity));
        Assert.Equal(expected, evaluation.DiscountMinorUnits > 0);
    }

    [Theory]
    [InlineData(10, 3, false)]
    [InlineData(9.5, 4, false)]
    [InlineData(10, 4, true)]
    [InlineData(12, 6, true)]
    [InlineData(12, 7, false)]
    public void Carton_threshold_ands_with_distinct_bounds(double cartons, int distinct, bool expected)
    {
        Discount discount = Scheme();
        var extra = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb8");
        Guid[] products = [ProductA, ProductB, ProductC, ProductD, ProductE, ProductF, extra];
        DiscountTier tier = Percent(discount.Id, 10m, null, 5m, 1, VolumeCalculationBasis.Carton, products, 4, 6);
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);
        DiscountEvaluation evaluation = Evaluate(discount, SpreadCarton(products[..distinct], cartons, 12));
        Assert.Equal(expected, evaluation.DiscountMinorUnits > 0);
    }

    [Theory]
    [InlineData(100_000_000, 4, false)]
    [InlineData(99_999_999, 5, false)]
    [InlineData(100_000_000, 5, true)]
    [InlineData(150_000_000, 7, true)]
    public void Amount_threshold_ands_with_minimum_distinct_products(long amount, int distinct, bool expected)
    {
        Discount discount = Scheme();
        Guid[] products = [ProductA, ProductB, ProductC, ProductD, ProductE, ProductF, Outside];
        DiscountTier tier = Percent(discount.Id, 100_000_000m, null, 5m, 1, VolumeCalculationBasis.Amount, products, 5, null);
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);
        DiscountEvaluation evaluation = Evaluate(discount, SpreadAmount(products[..distinct], amount));
        Assert.Equal(expected, evaluation.DiscountMinorUnits > 0);
    }

    [Fact]
    public void None_basis_awards_only_when_distinct_bounds_match()
    {
        Discount discount = Scheme();
        var extra = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb8");
        Guid[] products = [ProductA, ProductB, ProductC, ProductD, ProductE, ProductF, extra];
        DiscountTier tier = VolumeTierFixtures.Create(
            discount.Id, null, null, VolumeTierRewardKind.Percent, 3m, null, [], 1,
            VolumeCalculationBasis.None, products, 4, 6).Value;
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);

        Assert.Equal(0, Evaluate(discount, []).DiscountMinorUnits);
        Assert.Equal(0, Evaluate(discount, Spread(products, 3, 3)).DiscountMinorUnits);
        Assert.True(Evaluate(discount, Spread(products, 4, 4)).DiscountMinorUnits > 0);
        Assert.True(Evaluate(discount, Spread(products, 6, 6)).DiscountMinorUnits > 0);
        Assert.Equal(0, Evaluate(discount, Spread(products, 7, 7)).DiscountMinorUnits);
    }

    [Fact]
    public void Higher_tier_without_distinct_diversity_loses_to_the_lower_complete_tier()
    {
        Discount discount = Scheme();
        var extra1 = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb8");
        var extra2 = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb9");
        Guid[] products = [ProductA, ProductB, ProductC, ProductD, ProductE, ProductF, extra1, extra2];
        Assert.True(discount.ReplaceTiers([
            Percent(discount.Id, 5m, null, 3m, 1, VolumeCalculationBasis.Carton, products, 2, null),
            Percent(discount.Id, 10m, null, 5m, 2, VolumeCalculationBasis.Carton, products, 4, null),
            Percent(discount.Id, 20m, null, 10m, 3, VolumeCalculationBasis.Carton, products, 8, null)
        ]).IsSuccess);

        DiscountEvaluation evaluation = Evaluate(discount, SpreadCarton(products[..5], 22, 12));
        Assert.Equal(5m, Assert.Single(evaluation.Applied).AppliedTierPercent);
    }

    [Fact]
    public void Unrelated_and_repeated_products_do_not_inflate_the_distinct_count()
    {
        Discount discount = Scheme();
        Guid[] products = [ProductA, ProductB, ProductC, ProductD];
        DiscountTier tier = Percent(discount.Id, 1m, null, 5m, 1, VolumeCalculationBasis.Unit, products, 3, null);
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);

        DiscountEvaluation evaluation = Evaluate(discount, [
            Line(ProductA, 100),
            Line(ProductA, 20),
            Line(ProductB, 5),
            Line(Outside, 50)
        ]);
        Assert.Equal(0, evaluation.DiscountMinorUnits);
    }

    [Fact]
    public void Increasing_quantity_of_an_existing_product_does_not_raise_distinct_count()
    {
        Discount discount = Scheme();
        Guid[] products = [ProductA, ProductB, ProductC, ProductD];
        DiscountTier tier = Percent(discount.Id, 1m, null, 5m, 1, VolumeCalculationBasis.Unit, products, 2, null);
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);

        VolumeTierEligibility before = VolumeTierEligibilityEvaluator.Evaluate(
            discount.Id, discount.Tiers.Single(), [Line(ProductA, 10)]);
        VolumeTierEligibility after = VolumeTierEligibilityEvaluator.Evaluate(
            discount.Id, discount.Tiers.Single(), [Line(ProductA, 20)]);
        Assert.Equal(1, before.DistinctProductCount);
        Assert.Equal(1, after.DistinctProductCount);
        Assert.False(after.IsEligible);
    }

    [Fact]
    public void Fixed_reward_is_not_multiplied_by_distinct_product_count()
    {
        Discount discount = Scheme();
        Guid[] products = [ProductA, ProductB, ProductC, ProductD];
        DiscountTier tier = VolumeTierFixtures.Create(
            discount.Id, 1m, null, VolumeTierRewardKind.FixedAmount, null, 100_000m, [], 1,
            VolumeCalculationBasis.Unit, products, 2, null).Value;
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);
        DiscountEvaluation evaluation = Evaluate(discount, [
            Line(ProductA, 1, 600_000),
            Line(ProductB, 1, 400_000)
        ]);
        Assert.Equal(100_000, evaluation.DiscountMinorUnits);
    }

    [Fact]
    public void Existing_tier_without_distinct_bounds_keeps_previous_eligibility()
    {
        Discount discount = Scheme();
        DiscountTier tier = VolumeTierFixtures.Percent(
            discount.Id, 10m, null, 5m, 1, VolumeCalculationBasis.Carton, ProductA);
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);
        DiscountEvaluation evaluation = Evaluate(discount, [Line(ProductA, 120, 1_000, 12)]);
        Assert.True(evaluation.DiscountMinorUnits > 0);
        Assert.Null(tier.MinDistinctProducts);
        Assert.Null(tier.MaxDistinctProducts);
    }

    [Fact]
    public void Invalid_distinct_bounds_are_rejected()
    {
        Guid[] products = [ProductA, ProductB, ProductC, ProductD, ProductE];
        Assert.True(VolumeTierFixtures.Create(Guid.NewGuid(), 1m, null, VolumeTierRewardKind.Percent, 3m, null, [], 1, VolumeCalculationBasis.Unit, products, 0, null).IsFailure);
        Assert.True(VolumeTierFixtures.Create(Guid.NewGuid(), 1m, null, VolumeTierRewardKind.Percent, 3m, null, [], 1, VolumeCalculationBasis.Unit, products, -1, null).IsFailure);
        Assert.True(VolumeTierFixtures.Create(Guid.NewGuid(), 1m, null, VolumeTierRewardKind.Percent, 3m, null, [], 1, VolumeCalculationBasis.Unit, products, 7, 4).IsFailure);
        Assert.True(VolumeTierFixtures.Create(Guid.NewGuid(), 1m, null, VolumeTierRewardKind.Percent, 3m, null, [], 1, VolumeCalculationBasis.Unit, products, 6, null).IsFailure);
        Assert.True(VolumeTierFixtures.Create(Guid.NewGuid(), null, null, VolumeTierRewardKind.Percent, 3m, null, [], 1, VolumeCalculationBasis.None, products, null, null).IsFailure);
        Assert.True(VolumeTierFixtures.Create(Guid.NewGuid(), 1m, null, VolumeTierRewardKind.Percent, 3m, null, [], 1, VolumeCalculationBasis.None, products, 4, 6).IsFailure);
        Assert.False(VolumeCalculationBases.TryParse("Unknown", out _));
        Assert.False(VolumeCalculationBases.TryParse("", out VolumeCalculationBasis fallback) && fallback == VolumeCalculationBasis.None);
    }

    [Fact]
    public void Gift_reward_records_actual_distinct_count_on_the_snapshot()
    {
        Discount discount = Scheme();
        Guid[] products = [ProductA, ProductB, ProductC, ProductD];
        DiscountTierGiftOption gift = DiscountTierGiftOption.Create(Guid.NewGuid(), 0, [(ProductA, 1, "Piece")]).Value;
        DiscountTier tier = VolumeTierFixtures.Create(
            discount.Id, 1m, null, VolumeTierRewardKind.GiftChoice, null, null, [gift], 1,
            VolumeCalculationBasis.Unit, products, 2, 4).Value;
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);
        DiscountEvaluation evaluation = Evaluate(discount, [Line(ProductA, 1), Line(ProductB, 1)]);
        VolumeRewardDecision reward = Assert.Single(evaluation.VolumeRewards);
        Assert.Equal(2, reward.ActualDistinctProducts);
        Assert.Equal(2, reward.MinDistinctProducts);
        Assert.Equal(4, reward.MaxDistinctProducts);
        Assert.Equal(1, reward.TierOrder);
    }

    private static DiscountTier Percent(
        Guid discountId,
        decimal from,
        decimal? to,
        decimal percent,
        int order,
        VolumeCalculationBasis basis,
        Guid[] products,
        int? minDistinct,
        int? maxDistinct) =>
        VolumeTierFixtures.Create(
            discountId, from, to, VolumeTierRewardKind.Percent, percent, null, [], order, basis, products, minDistinct, maxDistinct).Value;

    private static DiscountLine[] Spread(Guid[] products, int distinct, int totalQuantity)
    {
        int each = Math.Max(1, totalQuantity / Math.Max(1, distinct));
        int remainder = totalQuantity - (each * distinct);
        return [.. products.Take(distinct).Select((product, index) => Line(product, each + (index == 0 ? remainder : 0)))];
    }

    private static DiscountLine[] SpreadCarton(Guid[] products, double cartons, int piecesPerCarton)
    {
        int totalPieces = (int)Math.Round(cartons * piecesPerCarton, MidpointRounding.AwayFromZero);
        return Spread(products, products.Length, totalPieces)
            .Select(line => line with { PiecesPerCarton = piecesPerCarton })
            .ToArray();
    }

    private static DiscountLine[] SpreadAmount(Guid[] products, long totalAmount)
    {
        long each = totalAmount / products.Length;
        long remainder = totalAmount - (each * products.Length);
        return [.. products.Select((product, index) => Line(product, 1, each + (index == 0 ? remainder : 0)))];
    }

    private static Discount Scheme() =>
        Discount.Create("volume", "VOL", DiscountCategory.Volume, PromotionValueKind.Percent, 0, 0, 0, 0, false, false, 1, 0, null, null, At).Value;

    private static DiscountLine Line(Guid productId, int quantity, long unitPrice = 1_000, int pieces = 1) =>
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
