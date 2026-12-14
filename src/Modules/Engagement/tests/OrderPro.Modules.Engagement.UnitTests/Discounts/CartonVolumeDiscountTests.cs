using System.Numerics;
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
        Assert.True(DiscountTierInputRules.IsValid("Piece", new DiscountTierInput("5", null, "Percent", 10, null, null)));
        Assert.False(DiscountTierInputRules.IsValid("Piece", new DiscountTierInput(null, null, "Percent", 10, null, null)));
    }

    [Fact]
    public void Exact_carton_share_does_not_treat_a_rounded_piece_count_as_the_bound()
    {
        Result<DiscountTier> created = DiscountTier.Create(Guid.NewGuid(), 0.125m, 0.125m, 0, 0, 10);
        Assert.True(created.IsSuccess);
        DiscountTier tier = created.Value;
        Assert.False(tier.QualifiesCarton(1, 12, 0));
        Assert.False(tier.QualifiesCarton(2, 12, 0));
        Assert.True(tier.QualifiesCartonShare(1, 8, 0));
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
        (BigInteger num, BigInteger den) = PositiveFractionMath.Sum(
        [
            (4, 12),
            (10, 15)
        ]);
        Assert.Equal(0, PositiveFractionMath.Compare(num, den, 1.00m));
        Assert.Equal(1.00m, PositiveFractionMath.ToDisplayDecimal(num, den, 100));

        (BigInteger shortNum, BigInteger shortDen) = PositiveFractionMath.Sum(
        [
            (4, 12),
            (9, 15)
        ]);
        Assert.True(PositiveFractionMath.Compare(shortNum, shortDen, 1.00m) < 0);
    }

    [Fact]
    public void Carton_ladder_exposes_next_tier_percent_as_target_reward()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> low = DiscountTier.Create(discount.Id, 1m, 3m, 0, 0, 4m);
        Result<DiscountTier> high = DiscountTier.Create(discount.Id, 6m, null, 0, 0, 8m);
        Assert.True(low.IsSuccess);
        Assert.True(high.IsSuccess);
        Assert.True(discount.ReplaceTiers([low.Value, high.Value]).IsSuccess);

        // 12 pieces/carton → 2 cartons counted; active tier 1–3 @ 4%, next 6 @ 8%.
        LadderProgress? progress = LadderProgressPolicy.Calculate(
            discount,
            [.. discount.Tiers],
            cartPieces: 24,
            piecesPerCarton: 12,
            eligibleAmountMinorUnits: 0);
        Assert.NotNull(progress);
        Assert.True(progress.IsActive);
        Assert.Equal("4٪", progress.ActiveLabel);
        Assert.Equal("8٪", progress.TargetReward);
        Assert.True(progress.RemainingQuantity > 0);
        Assert.Contains("6", progress.TargetLabel, StringComparison.Ordinal);
    }

    [Fact]
    public void Aggregate_progress_uses_shared_share_not_per_product_pieces()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 1.00m, null, 0, 0, 3);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);

        (BigInteger shortNum, BigInteger shortDen) = PositiveFractionMath.Sum(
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

        (BigInteger num, BigInteger den) = PositiveFractionMath.Sum(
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
        Assert.Null(VolumeQuantityPolicy.SelectTierFor(discount, discount.Tiers, 2, 12, 20_000));
        Assert.Null(VolumeQuantityPolicy.SelectTierFor(discount, discount.Tiers, 3, 12, 30_000));
        Assert.Equal(false, LadderProgressPolicy.Calculate(discount, [.. discount.Tiers], 1, 12)?.IsActive);
        Assert.Equal(false, LadderProgressPolicy.Calculate(discount, [.. discount.Tiers], 2, 12)?.IsActive);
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


    [Fact]
    public void Three_thirds_reach_one_carton_in_the_engine()
    {
        Discount discount = CartonScheme();
        DiscountTier tier = DiscountTier.Create(discount.Id, 1m, 1m, 0, 0, 10m).Value;
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);
        DiscountLine[] lines = Enumerable.Range(0, 3)
            .Select(_ => new DiscountLine(Guid.NewGuid(), Guid.NewGuid(), null, 4, 1000, 12, new HashSet<Guid>()))
            .ToArray();

        Assert.Equal(1200, EvaluateDetailed(discount, lines).DiscountMinorUnits);
    }

    [Fact]
    public void Repeated_product_uses_each_lines_pack_and_does_not_pool_other_branches()
    {
        Discount discount = CartonScheme();
        DiscountTier tier = DiscountTier.Create(discount.Id, 1m, 1m, 0, 0, 10m).Value;
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var product = Guid.NewGuid();
        DiscountLine first = new(Guid.NewGuid(), product, vendor, 4, 1000, 12, new HashSet<Guid>(), branch);
        DiscountLine second = first with { ItemId = Guid.NewGuid(), Quantity = 10, PiecesPerCarton = 15 };
        DiscountLine unknown = first with { ItemId = Guid.NewGuid(), Quantity = 7, PiecesPerCarton = 0 };
        DiscountLine otherBranch = first with { ItemId = Guid.NewGuid(), VendorBranchId = Guid.NewGuid() };

        Assert.Equal(0, EvaluateDetailed(discount, [unknown, first, otherBranch]).DiscountMinorUnits);
        DiscountEvaluation result = EvaluateDetailed(discount, [unknown, first, second, otherBranch]);
        Assert.Equal(2100, result.DiscountMinorUnits);
        Assert.DoesNotContain(Assert.Single(result.Applied).Allocations, line => line.ItemId == otherBranch.ItemId);
        Assert.Equal(result.DiscountMinorUnits,
            EvaluateDetailed(discount, [otherBranch, second, first, unknown]).DiscountMinorUnits);
    }

    [Theory]
    [InlineData(2500, 2499, -1)]
    [InlineData(2500, 2500, 0)]
    [InlineData(2500, 2501, 1)]
    [InlineData(3300, 3299, -1)]
    [InlineData(3300, 3300, 0)]
    [InlineData(3300, 3301, 1)]
    public void Aggregate_bounds_use_the_exact_decimal_at_all_three_sides(int boundUnits, int quantity, int comparison)
    {
        Discount discount = CartonScheme();
        decimal bound = boundUnits / 10000m;
        DiscountTier tier = DiscountTier.Create(discount.Id, bound, bound, 0, 0, 10m).Value;
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);
        DiscountLine line = new(Guid.NewGuid(), Guid.NewGuid(), null, quantity, 1000, 10000, new HashSet<Guid>());

        Assert.Equal(comparison, PositiveFractionMath.Compare(quantity, 10000, bound));
        Assert.Equal(comparison == 0 ? quantity * 100L : 0L, EvaluateDetailed(discount, [line]).DiscountMinorUnits);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Distinct_packs_match_an_independent_reference_in_both_orders(bool extendPastInt128)
    {
        int[] sizes = [2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47, 53, 59, 61, 67, 71, 73, 79];
        if (extendPastInt128)
        {
            sizes = [.. sizes, 83, 89, 97, 101, 103, 107, 109, 113];
        }

        BigInteger denominator = sizes.Aggregate(BigInteger.One, (product, size) => product * size);
        BigInteger numerator = sizes.Aggregate(BigInteger.Zero, (sum, size) => sum + denominator / size);
        long milliCartons = (long)((2000 * numerator + denominator) / (2 * denominator));

        Discount discount = CartonScheme();
        DiscountTier firstTier = DiscountTier.Create(discount.Id, 1.75m, null, 0, 0, 10m).Value;
        DiscountTier secondTier = DiscountTier.Create(discount.Id, 2m, null, 0, 0, 20m).Value;
        Assert.True(discount.ReplaceTiers([firstTier, secondTier]).IsSuccess);
        DiscountLine[] lines = sizes.Select(size =>
            new DiscountLine(Guid.NewGuid(), Guid.NewGuid(), null, 1, 1000, size, new HashSet<Guid>())).ToArray();

        for (int order = 0; order < 2; order++)
        {
            (BigInteger actualNumerator, BigInteger actualDenominator) =
                PositiveFractionMath.Sum(lines.Select(line => (line.Quantity, line.PiecesPerCarton)));
            Assert.Equal(numerator, actualNumerator);
            Assert.Equal(denominator, actualDenominator);
            Assert.Equal(lines.Length * 100L, EvaluateDetailed(discount, lines).DiscountMinorUnits);
            LadderProgress progress = Assert.IsType<LadderProgress>(LadderProgressPolicy.CalculateCartonAggregate(
                discount, [firstTier, secondTier], actualNumerator, actualDenominator, lines.Length * 1000L));
            Assert.True(progress.IsActive);
            Assert.Equal(milliCartons, progress.CountedQuantity);
            Assert.Equal(2000, progress.TargetQuantity);
            Assert.Equal((int)(50 * numerator / denominator), progress.ProgressPercent);
            Array.Reverse(lines);
        }
    }

    [Fact]
    public void Fixed_amount_pools_carton_share_like_percent_and_splits_by_line_base()
    {
        Discount discount = CartonFixedScheme(50_000m);
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 1.00m, null, 0, 0, 50_000m);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);

        // 6/12 + 10/20 = 1.00 carton; bases 60k : 40k → 30k / 20k of the 50k grant.
        DiscountLine sixty = new(Guid.NewGuid(), Guid.NewGuid(), null, 6, 10_000, 12, new HashSet<Guid>());
        DiscountLine forty = new(Guid.NewGuid(), Guid.NewGuid(), null, 10, 4_000, 20, new HashSet<Guid>());
        DiscountEvaluation result = EvaluateDetailed(discount, [sixty, forty]);
        Assert.Equal(50_000, result.DiscountMinorUnits);
        IReadOnlyList<DiscountAllocation> allocations = Assert.Single(result.Applied).Allocations;
        Assert.Equal(30_000, Assert.Single(allocations, x => x.ItemId == sixty.ItemId).AmountMinorUnits);
        Assert.Equal(20_000, Assert.Single(allocations, x => x.ItemId == forty.ItemId).AmountMinorUnits);

        DiscountLine shortForty = forty with { ItemId = Guid.NewGuid(), Quantity = 9 };
        Assert.Equal(0, EvaluateDetailed(discount, [sixty, shortForty]).DiscountMinorUnits);
    }

    [Fact]
    public void Fixed_amount_six_of_twelve_plus_twelve_of_twenty_four_is_one_carton()
    {
        Discount discount = CartonFixedScheme(40_000m);
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 1.00m, null, 0, 0, 40_000m);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);

        // 6/12 + 12/24 = 0.5 + 0.5 = 1.00 carton; bases 60k : 120k → 13_333 / 26_667.
        DiscountLine twelvePack = new(Guid.NewGuid(), Guid.NewGuid(), null, 6, 10_000, 12, new HashSet<Guid>());
        DiscountLine twentyFourPack = new(Guid.NewGuid(), Guid.NewGuid(), null, 12, 10_000, 24, new HashSet<Guid>());
        DiscountEvaluation result = EvaluateDetailed(discount, [twelvePack, twentyFourPack]);
        Assert.Equal(40_000, result.DiscountMinorUnits);
        AppliedDiscount applied = Assert.Single(result.Applied);
        Assert.Equal(40_000, applied.AppliedTierFixedAmountMinorUnits);
        Assert.Equal(40_000, applied.Allocations.Sum(allocation => allocation.AmountMinorUnits));
        Assert.Equal(
            40_000,
            Assert.Single(applied.Allocations, x => x.ItemId == twelvePack.ItemId).AmountMinorUnits
            + Assert.Single(applied.Allocations, x => x.ItemId == twentyFourPack.ItemId).AmountMinorUnits);
    }

    [Fact]
    public void Fixed_amount_uses_only_the_active_tier_value_not_a_sum_of_tiers()
    {
        Discount discount = CartonFixedScheme(10_000m);
        Result<DiscountTier> first = DiscountTier.Create(discount.Id, 1.00m, 1.99m, 0, 0, 50_000m);
        Result<DiscountTier> second = DiscountTier.Create(discount.Id, 2.00m, null, 0, 0, 80_000m);
        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.True(discount.ReplaceTiers([first.Value, second.Value]).IsSuccess);

        DiscountLine line = new(Guid.NewGuid(), Guid.NewGuid(), null, 24, 10_000, 12, new HashSet<Guid>());
        Assert.Equal(80_000, EvaluateDetailed(discount, [line]).DiscountMinorUnits);
    }

    [Fact]
    public void Fixed_amount_ignores_other_branch_and_outside_scheme_products()
    {
        Discount discount = CartonFixedScheme(50_000m);
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 1.00m, null, 0, 0, 50_000m);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);

        var inSchemeA = Guid.NewGuid();
        var inSchemeB = Guid.NewGuid();
        var outsider = Guid.NewGuid();
        var branch = Guid.NewGuid();
        DiscountCandidate candidate = new(
            discount,
            new HashSet<Guid> { inSchemeA, inSchemeB },
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            [.. discount.Tiers]);

        DiscountLine a = new(Guid.NewGuid(), inSchemeA, null, 6, 10_000, 12, new HashSet<Guid>(), branch);
        DiscountLine b = new(Guid.NewGuid(), inSchemeB, null, 10, 4_000, 20, new HashSet<Guid>(), branch);
        DiscountLine otherBranch = a with { ItemId = Guid.NewGuid(), VendorBranchId = Guid.NewGuid() };
        DiscountLine outside = new(Guid.NewGuid(), outsider, null, 100, 10_000, 10, new HashSet<Guid>(), branch);

        DiscountAudience audience = new(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []);
        Result<DiscountEvaluation> incomplete = DiscountEngine.Evaluate(
            [a, otherBranch, outside], audience, [candidate], At);
        Assert.True(incomplete.IsSuccess);
        Assert.Equal(0, incomplete.Value.DiscountMinorUnits);

        Result<DiscountEvaluation> complete = DiscountEngine.Evaluate(
            [a, b, otherBranch, outside], audience, [candidate], At);
        Assert.True(complete.IsSuccess);
        Assert.Equal(50_000, complete.Value.DiscountMinorUnits);
        DiscountAllocation[] granted =
        [
            .. Assert.Single(complete.Value.Applied).Allocations
                .Where(allocation => allocation.AmountMinorUnits > 0)
        ];
        Assert.Equal(2, granted.Length);
        Assert.DoesNotContain(granted, allocation => allocation.ItemId == otherBranch.ItemId);
        Assert.DoesNotContain(granted, allocation => allocation.ItemId == outside.ItemId);
    }

    [Fact]
    public void Fixed_amount_no_tier_scheme_uses_aggregate_minimum_share_once()
    {
        Result<Discount> created = Discount.Create(
            "carton-fixed-flat",
            "CARTONFLAT",
            DiscountCategory.Volume,
            PromotionValueKind.Fixed,
            40_000m,
            0,
            0,
            1,
            false,
            false,
            1,
            0,
            null,
            null,
            At);
        Assert.True(created.IsSuccess);
        created.Value.ConfigureMethodAndUnit(null, DiscountQuantityUnit.Carton);
        Discount discount = created.Value;
        Assert.Empty(discount.Tiers);

        DiscountLine first = new(Guid.NewGuid(), Guid.NewGuid(), null, 6, 10_000, 12, new HashSet<Guid>());
        DiscountLine second = new(Guid.NewGuid(), Guid.NewGuid(), null, 10, 4_000, 20, new HashSet<Guid>());
        Assert.Equal(0, EvaluateDetailed(discount, [first]).DiscountMinorUnits);
        Assert.Equal(40_000, EvaluateDetailed(discount, [first, second]).DiscountMinorUnits);
    }

    [Fact]
    public void Carton_basis_does_not_also_require_an_amount_bound()
    {
        Discount discount = CartonFixedScheme(50_000m);
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 1.00m, null, 100_000m, 0, 50_000m);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);

        DiscountLine oneCarton = new(Guid.NewGuid(), Guid.NewGuid(), null, 12, 5_000, 12, new HashSet<Guid>());
        Assert.Equal(50_000, EvaluateDetailed(discount, [oneCarton]).DiscountMinorUnits);
    }

    [Fact]
    public void Fixed_and_percent_select_the_same_aggregate_tier_for_shared_share()
    {
        Discount percent = CartonScheme();
        Discount fixedAmount = CartonFixedScheme(50_000m);
        Result<DiscountTier> percentTier = DiscountTier.Create(percent.Id, 1.00m, null, 0, 0, 10m);
        Result<DiscountTier> fixedTier = DiscountTier.Create(fixedAmount.Id, 1.00m, null, 0, 0, 50_000m);
        Assert.True(percentTier.IsSuccess);
        Assert.True(fixedTier.IsSuccess);
        Assert.True(percent.ReplaceTiers([percentTier.Value]).IsSuccess);
        Assert.True(fixedAmount.ReplaceTiers([fixedTier.Value]).IsSuccess);

        DiscountLine a = new(Guid.NewGuid(), Guid.NewGuid(), null, 6, 10_000, 12, new HashSet<Guid>());
        DiscountLine b = new(Guid.NewGuid(), Guid.NewGuid(), null, 10, 4_000, 20, new HashSet<Guid>());
        Assert.True(EvaluateDetailed(percent, [a, b]).DiscountMinorUnits > 0);
        Assert.Equal(50_000, EvaluateDetailed(fixedAmount, [a, b]).DiscountMinorUnits);

        DiscountLine shortB = b with { ItemId = Guid.NewGuid(), Quantity = 9 };
        Assert.Equal(0, EvaluateDetailed(percent, [a, shortB]).DiscountMinorUnits);
        Assert.Equal(0, EvaluateDetailed(fixedAmount, [a, shortB]).DiscountMinorUnits);
    }

    [Fact]
    public void Percent_reports_applied_tier_when_purchase_overshoots_lower_step()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> low = DiscountTier.Create(discount.Id, 0.50m, 0.99m, 0, 0, 3m);
        Result<DiscountTier> high = DiscountTier.Create(discount.Id, 1.00m, null, 0, 0, 5m);
        Assert.True(low.IsSuccess);
        Assert.True(high.IsSuccess);
        Assert.True(discount.ReplaceTiers([low.Value, high.Value]).IsSuccess);

        DiscountLine line = new(Guid.NewGuid(), Guid.NewGuid(), null, 12, 10_000, 12, new HashSet<Guid>());
        DiscountEvaluation result = EvaluateDetailed(discount, [line]);
        AppliedDiscount applied = Assert.Single(result.Applied);
        Assert.Equal(5m, applied.AppliedTierPercent);
        Assert.Null(applied.AppliedTierFixedAmountMinorUnits);
        Assert.Equal(6_000, applied.AmountMinorUnits);
    }

    [Fact]
    public void Six_of_twelve_alone_is_half_carton_tier()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 0.50m, null, 0, 0, 10m);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);

        DiscountLine line = new(Guid.NewGuid(), Guid.NewGuid(), null, 6, 10_000, 12, new HashSet<Guid>());
        DiscountEvaluation result = EvaluateDetailed(discount, [line]);
        Assert.Equal(6_000, result.DiscountMinorUnits); // 10% of 60_000
        Assert.Equal(6_000, Assert.Single(result.Applied).Allocations.Sum(x => x.AmountMinorUnits));
    }

    [Fact]
    public void Three_of_twenty_four_alone_is_one_eighth_carton_tier()
    {
        Discount discount = CartonScheme();
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 0.125m, 0.125m, 0, 0, 8m);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);

        DiscountLine line = new(Guid.NewGuid(), Guid.NewGuid(), null, 3, 10_000, 24, new HashSet<Guid>());
        DiscountEvaluation result = EvaluateDetailed(discount, [line]);
        Assert.Equal(2_400, result.DiscountMinorUnits); // 8% of 30_000
        Assert.Equal(0, EvaluateDetailed(discount, [line with { ItemId = Guid.NewGuid(), Quantity = 2 }]).DiscountMinorUnits);
    }

    [Fact]
    public void Carton_fixed_metadata_matches_amount_after_maximum_discount_cap()
    {
        Result<Discount> created = Discount.Create(
            "carton-fixed-cap",
            "CARTONCAP",
            DiscountCategory.Volume,
            PromotionValueKind.Fixed,
            50_000m,
            0,
            30_000m,
            0,
            false,
            false,
            0,
            0,
            null,
            null,
            At);
        Assert.True(created.IsSuccess);
        created.Value.ConfigureMethodAndUnit(null, DiscountQuantityUnit.Carton);
        Discount discount = created.Value;
        Result<DiscountTier> tier = DiscountTier.Create(discount.Id, 1.00m, null, 0, 0, 50_000m);
        Assert.True(tier.IsSuccess);
        Assert.True(discount.ReplaceTiers([tier.Value]).IsSuccess);

        DiscountLine line = new(Guid.NewGuid(), Guid.NewGuid(), null, 12, 10_000, 12, new HashSet<Guid>());
        DiscountEvaluation result = EvaluateDetailed(discount, [line]);
        AppliedDiscount applied = Assert.Single(result.Applied);
        Assert.Equal(30_000, result.DiscountMinorUnits);
        Assert.Equal(30_000, applied.AmountMinorUnits);
        Assert.Equal(30_000, applied.AppliedTierFixedAmountMinorUnits);
        Assert.Equal(30_000, applied.Allocations.Sum(x => x.AmountMinorUnits));
        Assert.True(applied.Allocations.All(x => x.AmountMinorUnits <= 120_000));
    }

    private static Discount CartonScheme()
    {
        Result<Discount> created = Discount.Create("carton-volume", "CARTONVOL", DiscountCategory.Volume,
            PromotionValueKind.Percent, 50m, 0, 0, 0, false, false, 1, 0, null, null, At);
        Assert.True(created.IsSuccess);
        created.Value.ConfigureMethodAndUnit(null, DiscountQuantityUnit.Carton);
        return created.Value;
    }

    private static Discount CartonFixedScheme(decimal value)
    {
        Result<Discount> created = Discount.Create("carton-fixed", "CARTONFIX", DiscountCategory.Volume,
            PromotionValueKind.Fixed, value, 0, 0, 0, false, false, 0, 0, null, null, At);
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
