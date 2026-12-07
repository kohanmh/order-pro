using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class CartonVolumeDiscountTests
{
    private static readonly DateTime At = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("۰٫۱۲۵", 0.125)]
    [InlineData("0.125", 0.125)]
    [InlineData("  ", null)]
    public void Carton_input_preserves_decimal_value_and_blank_bound(string text, double? expected)
    {
        Assert.True(DiscountQuantityText.TryParse(text, true, out decimal? value));
        Assert.Equal(expected is null ? null : (decimal?)expected.Value, value);
    }

    [Theory]
    [InlineData("1/3", true)]
    [InlineData("0.3333333", true)]
    [InlineData("999999999999.999999", false)]
    [InlineData("1000000000000.00", true)]
    [InlineData("0.5", true)]
    [InlineData("1.00", false)]
    [InlineData("1.1", false)]
    public void Input_rejects_non_decimal_fraction_overflow_and_invalid_scale(string text, bool carton) =>
        Assert.False(DiscountQuantityText.TryParse(text, carton, out _));

    [Fact]
    public void Piece_bounds_require_integers_but_blank_is_unbounded()
    {
        Assert.True(DiscountQuantityText.TryParse("۵", false, out decimal? five));
        Assert.Equal(5m, five);
        Assert.True(DiscountQuantityText.TryParse("", false, out decimal? empty));
        Assert.Null(empty);
        Assert.False(DiscountQuantityText.TryParse("5.00", false, out _));
        Assert.False(DiscountQuantityText.TryParse("2147483648", false, out _));
        Assert.True(DiscountTierInputRules.IsValid("Piece", new DiscountTierInput("0", "5", 0, 0, 10)));
        Assert.False(DiscountTierInputRules.IsValid("Piece", new DiscountTierInput(null, null, 0, 0, 10)));
    }

    [Fact]
    public void Min_and_max_round_half_up_to_two_pieces()
    {
        Result<DiscountTier> created = DiscountTier.Create(Guid.NewGuid(), 0.125m, 0.125m, 0, 0, 10);
        Assert.True(created.IsSuccess);
        DiscountTier tier = created.Value;
        Assert.Equal(2, tier.FirstPiecesForMinimum(12));
        Assert.False(tier.QualifiesCarton(1, 12, 0));
        Assert.True(tier.QualifiesCarton(2, 12, 0));
        Assert.False(tier.QualifiesCarton(3, 12, 0));
    }

    [Theory]
    [InlineData(0.20, 12, 2)]
    [InlineData(0.33, 12, 4)]
    [InlineData(0.125, 12, 2)]
    [InlineData(0.20, 24, 5)]
    public void Carton_minimum_and_maximum_are_inclusive_after_half_up_conversion(
        double bound, int piecesPerCarton, int expectedPieces)
    {
        Result<DiscountTier> created = DiscountTier.Create(Guid.NewGuid(), (decimal)bound, (decimal)bound, 0, 0, 10);
        Assert.True(created.IsSuccess);
        DiscountTier tier = created.Value;
        Assert.Equal(expectedPieces, tier.FirstPiecesForMinimum(piecesPerCarton));
        Assert.False(tier.QualifiesCarton(expectedPieces - 1, piecesPerCarton, 0));
        Assert.True(tier.QualifiesCarton(expectedPieces, piecesPerCarton, 0));
        Assert.False(tier.QualifiesCarton(expectedPieces + 1, piecesPerCarton, 0));
    }

    [Fact]
    public void Two_products_pool_carton_share_for_one_tier_and_split_by_line_base()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> low = DiscountTier.Create(discount.Id, 0.20m, 0.32m, 0, 0, 10);
        Result<DiscountTier> high = DiscountTier.Create(discount.Id, 0.33m, null, 0, 0, 20);
        Assert.True(low.IsSuccess);
        Assert.True(high.IsSuccess);
        Assert.True(discount.ReplaceTiers([low.Value, high.Value]).IsSuccess);

        var firstProduct = Guid.NewGuid();
        var secondProduct = Guid.NewGuid();
        // 2/12 + 8/24 = 0.5 cartons → high tier (0.33+) at 20% of every eligible line.
        DiscountLine first = new(Guid.NewGuid(), firstProduct, null, 1, 10_000, 12, new HashSet<Guid>());
        DiscountLine second = new(Guid.NewGuid(), firstProduct, null, 1, 10_000, 12, new HashSet<Guid>());
        DiscountLine third = new(Guid.NewGuid(), secondProduct, null, 8, 10_000, 24, new HashSet<Guid>());

        DiscountEvaluation result = EvaluateDetailed(discount, [first, second, third]);
        Assert.Equal(20_000, result.DiscountMinorUnits);
        IReadOnlyList<DiscountAllocation> allocations = Assert.Single(result.Applied).Allocations;
        Assert.Equal(2_000, Assert.Single(allocations, x => x.ItemId == first.ItemId).AmountMinorUnits);
        Assert.Equal(2_000, Assert.Single(allocations, x => x.ItemId == second.ItemId).AmountMinorUnits);
        Assert.Equal(16_000, Assert.Single(allocations, x => x.ItemId == third.ItemId).AmountMinorUnits);
    }

    [Fact]
    public void Four_of_twelve_plus_ten_of_fifteen_hits_exact_one_carton_tier()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 1.00m, null, 0, 0, 3);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);

        DiscountLine twelve = new(Guid.NewGuid(), Guid.NewGuid(), null, 4, 12_000, 12, new HashSet<Guid>());
        DiscountLine fifteen = new(Guid.NewGuid(), Guid.NewGuid(), null, 10, 15_000, 15, new HashSet<Guid>());
        DiscountEvaluation hit = EvaluateDetailed(discount, [twelve, fifteen]);
        Assert.Equal(5_940, hit.DiscountMinorUnits); // 3% of (4*12000 + 10*15000) = 3% of 198000

        DiscountLine shortFifteen = new(Guid.NewGuid(), Guid.NewGuid(), null, 9, 15_000, 15, new HashSet<Guid>());
        Assert.Equal(0, EvaluateDetailed(discount, [twelve, shortFifteen]).DiscountMinorUnits);
    }

    [Fact]
    public void Product_outside_scheme_or_without_packaging_is_excluded_from_carton_share()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 1.00m, null, 0, 0, 3);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);

        var inSchemeA = Guid.NewGuid();
        var inSchemeB = Guid.NewGuid();
        var outsider = Guid.NewGuid();
        DiscountCandidate candidate = new(
            discount,
            new HashSet<Guid> { inSchemeA, inSchemeB },
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            [.. discount.Tiers]);

        DiscountLine a = new(Guid.NewGuid(), inSchemeA, null, 4, 10_000, 12, new HashSet<Guid>());
        DiscountLine b = new(Guid.NewGuid(), inSchemeB, null, 10, 10_000, 15, new HashSet<Guid>());
        DiscountLine other = new(Guid.NewGuid(), outsider, null, 100, 10_000, 10, new HashSet<Guid>());
        DiscountLine unknownPack = new(Guid.NewGuid(), inSchemeB, null, 100, 10_000, 0, new HashSet<Guid>());

        DiscountAudience audience = new(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []);
        Result<DiscountEvaluation> withOutsider = DiscountEngine.Evaluate(
            [a, other], audience, [candidate], At);
        Assert.True(withOutsider.IsSuccess);
        Assert.Equal(0, withOutsider.Value.DiscountMinorUnits);

        Result<DiscountEvaluation> withUnknown = DiscountEngine.Evaluate(
            [a, unknownPack], audience, [candidate], At);
        Assert.True(withUnknown.IsSuccess);
        Assert.Equal(0, withUnknown.Value.DiscountMinorUnits);

        Result<DiscountEvaluation> complete = DiscountEngine.Evaluate(
            [a, b], audience, [candidate], At);
        Assert.True(complete.IsSuccess);
        Assert.True(complete.Value.DiscountMinorUnits > 0);
    }

    [Fact]
    public void Carton_tier_does_not_apply_when_packaging_is_unknown()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 0.20m, null, 0, 0, 10);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);
        Assert.False(tier.Value.QualifiesCarton(100, 0, 0));
        Assert.Null(VolumeQuantityPolicy.SelectTierFor(discount, discount.Tiers, 100, 0, 1_000_000));
        Assert.Null(tier.Value.FirstPiecesForMinimum(0));

        DiscountLine line = new(Guid.NewGuid(), Guid.NewGuid(), null, 100, 10_000, 0, new HashSet<Guid>());
        Assert.Equal(0, EvaluateDetailed(discount, [line]).DiscountMinorUnits);
    }

    [Fact]
    public void A_carton_tier_uses_each_products_actual_pack_size_in_the_shared_sum()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 0.20m, null, 0, 0, 10);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);

        // 2/12 + 2/24 = 0.166+0.083 = 0.25 → one shared 10% tier on both lines.
        DiscountLine smallPack = new(Guid.NewGuid(), Guid.NewGuid(), null, 2, 10_000, 12, new HashSet<Guid>());
        DiscountLine largePack = new(Guid.NewGuid(), Guid.NewGuid(), null, 2, 10_000, 24, new HashSet<Guid>());
        Assert.Equal(4_000, EvaluateDetailed(discount, [smallPack, largePack]).DiscountMinorUnits);
        Assert.Equal(5, tier.Value.FirstPiecesForMinimum(24));
    }

    [Fact]
    public void Exact_fraction_sum_accepts_one_carton_without_display_rounding()
    {
        (Int128 num, Int128 den) = CartonShareMath.Sum(
        [
            (4, 12),
            (10, 15)
        ]);
        Assert.Equal(0, CartonShareMath.Compare(num, den, 1.00m));
        Assert.Equal(1.00m, CartonShareMath.ToDisplayDecimal(num, den));

        (Int128 shortNum, Int128 shortDen) = CartonShareMath.Sum(
        [
            (4, 12),
            (9, 15)
        ]);
        Assert.True(CartonShareMath.Compare(shortNum, shortDen, 1.00m) < 0);
    }

    [Fact]
    public void Aggregate_progress_uses_shared_share_not_per_product_pieces()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 1.00m, null, 0, 0, 3);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);

        (Int128 shortNum, Int128 shortDen) = CartonShareMath.Sum(
        [
            (4, 12),
            (9, 15)
        ]);
        LadderProgress? incomplete = LadderProgressPolicy.CalculateCartonAggregate(
            discount,
            [.. discount.Tiers],
            shortNum,
            shortDen,
            0);
        Assert.NotNull(incomplete);
        Assert.False(incomplete.IsActive);
        Assert.Equal(DiscountProgressMetrics.CartonShare, incomplete.Metric);
        Assert.Equal(933, incomplete.CountedQuantity); // 0.933 cartons in milli-cartons

        (Int128 num, Int128 den) = CartonShareMath.Sum(
        [
            (4, 12),
            (10, 15)
        ]);
        LadderProgress? complete = LadderProgressPolicy.CalculateCartonAggregate(
            discount,
            [.. discount.Tiers],
            num,
            den,
            198_000);
        Assert.NotNull(complete);
        Assert.True(complete.IsActive);
        Assert.Equal(1000, complete.CountedQuantity);
    }

    [Fact]
    public void Piece_rounded_bounds_still_apply_to_single_product_helpers()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> created = DiscountTier.Create(discount.Id, 0.125m, 0.125m, 0, 0, 10);
        Assert.True(created.IsSuccess);
        Assert.True(discount.ReplaceTiers([created.Value]).IsSuccess);

        Assert.Null(VolumeQuantityPolicy.SelectTierFor(discount, discount.Tiers, 1, 12, 10_000));
        Assert.Same(created.Value, VolumeQuantityPolicy.SelectTierFor(discount, discount.Tiers, 2, 12, 20_000));
        Assert.Null(VolumeQuantityPolicy.SelectTierFor(discount, discount.Tiers, 3, 12, 30_000));
        Assert.Equal(false, LadderProgressPolicy.Calculate(discount, [.. discount.Tiers], 1, 12)?.IsActive);
        Assert.Equal(true, LadderProgressPolicy.Calculate(discount, [.. discount.Tiers], 2, 12)?.IsActive);
        Assert.Equal(false, LadderProgressPolicy.Calculate(discount, [.. discount.Tiers], 3, 12)?.IsActive);
        // Exact carton-share engine: 2/12 ≈ 0.166 exceeds MaxQuantity 0.125.
        Assert.Equal(0, Evaluate(discount, 2));
    }

    [Fact]
    public void Carton_percent_engine_uses_exact_share_for_open_max_tiers()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> created = DiscountTier.Create(discount.Id, 0.125m, null, 0, 0, 10);
        Assert.True(created.IsSuccess);
        Assert.True(discount.ReplaceTiers([created.Value]).IsSuccess);

        Assert.Equal(0, Evaluate(discount, 1));
        Assert.Equal(2_000, Evaluate(discount, 2));
        Assert.Equal(3_000, Evaluate(discount, 3));
    }

    [Fact]
    public void Tier_rejects_reversed_and_unbounded_empty_bounds()
    {
        Assert.True(DiscountTier.Create(Guid.NewGuid(), 0.50m, 0.25m, 0, 0, 10).IsFailure);
        Assert.True(DiscountTier.Create(Guid.NewGuid(), null, null, 0, 0, 10).IsFailure);
        Assert.True(DiscountTier.Create(Guid.NewGuid(), 0.25m, null, 0, 0, 10).IsSuccess);
    }

    private static Discount CartonScheme()
    {
        Result<Discount> created = Discount.Create("carton-volume", "CARTONVOL", DiscountCategory.Volume,
            PromotionValueKind.Percent, 50m, 0, 0, 0, false, false, 1, 0, null, null, At);
        Assert.True(created.IsSuccess);
        created.Value.ConfigureMethodAndUnit(null, DiscountQuantityUnit.Carton);
        return created.Value;
    }

    private static long Evaluate(Discount discount, int quantity)
    {
        DiscountLine line = new(Guid.NewGuid(), Guid.NewGuid(), null, quantity, 10_000, 12, new HashSet<Guid>());
        return EvaluateDetailed(discount, [line]).DiscountMinorUnits;
    }

    private static DiscountEvaluation EvaluateDetailed(Discount discount, IReadOnlyList<DiscountLine> lines)
    {
        DiscountCandidate candidate = new(discount, new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(),
            new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(), [.. discount.Tiers]);
        DiscountAudience audience = new(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []);
        Result<DiscountEvaluation> result = DiscountEngine.Evaluate(lines, audience, [candidate], At);
        Assert.True(result.IsSuccess);
        return result.Value;
    }
}
