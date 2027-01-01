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
        var productId = Guid.NewGuid();
        Assert.True(DiscountTierInputRules.IsValid(
            "Volume",
            new DiscountTierInput("5", null, "Percent", 10, null, null, 1, Products: [new DiscountTierProductInput(productId)])));
        Assert.False(DiscountTierInputRules.IsValid(
            "Volume",
            new DiscountTierInput(null, null, "Percent", 10, null, null, 1, Products: [new DiscountTierProductInput(productId)])));
    }

    [Fact]
    public void Exact_carton_share_does_not_treat_a_rounded_piece_count_as_the_bound()
    {
        var productId = Guid.NewGuid();
        DiscountTier tier = VolumeTierFixtures.Percent(Guid.NewGuid(), 0.125m, 0.125m, 10, 1, VolumeCalculationBasis.Carton, productId);
        Assert.False(VolumeTierEligibilityEvaluator.Evaluate(
            Guid.Empty,
            tier,
            [new DiscountLine(Guid.NewGuid(), productId, null, 1, 1000, 12, new HashSet<Guid>())]).IsEligible);
        Assert.False(VolumeTierEligibilityEvaluator.Evaluate(
            Guid.Empty,
            tier,
            [new DiscountLine(Guid.NewGuid(), productId, null, 2, 1000, 12, new HashSet<Guid>())]).IsEligible);
        Assert.True(VolumeTierEligibilityEvaluator.Evaluate(
            Guid.Empty,
            tier,
            [new DiscountLine(Guid.NewGuid(), productId, null, 1, 1000, 8, new HashSet<Guid>())]).IsEligible);
    }

    [Fact]
    public void Two_products_pool_carton_share_for_one_tier_and_split_by_line_base()
    {
        Discount discount = CartonScheme();
        var firstProduct = Guid.NewGuid();
        var secondProduct = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 0.20m, 0.32m, 10, 1, VolumeCalculationBasis.Carton, firstProduct, secondProduct),
            VolumeTierFixtures.Percent(discount.Id, 0.33m, null, 20, 2, VolumeCalculationBasis.Carton, firstProduct, secondProduct)
        ]).IsSuccess);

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
        var twelveId = Guid.NewGuid();
        var fifteenId = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 1.00m, null, 3, 1, VolumeCalculationBasis.Carton, twelveId, fifteenId)
        ]).IsSuccess);

        DiscountLine twelve = new(Guid.NewGuid(), twelveId, null, 4, 12_000, 12, new HashSet<Guid>());
        DiscountLine fifteen = new(Guid.NewGuid(), fifteenId, null, 10, 15_000, 15, new HashSet<Guid>());
        Assert.Equal(5_940, EvaluateDetailed(discount, [twelve, fifteen]).DiscountMinorUnits);

        DiscountLine shortFifteen = new(Guid.NewGuid(), fifteenId, null, 9, 15_000, 15, new HashSet<Guid>());
        Assert.Equal(0, EvaluateDetailed(discount, [twelve, shortFifteen]).DiscountMinorUnits);
    }

    [Fact]
    public void Product_outside_scheme_or_without_packaging_is_excluded_from_carton_share()
    {
        Discount discount = CartonScheme();
        var inSchemeA = Guid.NewGuid();
        var inSchemeB = Guid.NewGuid();
        var outsider = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 1.00m, null, 3, 1, VolumeCalculationBasis.Carton, inSchemeA, inSchemeB)
        ]).IsSuccess);

        DiscountLine a = new(Guid.NewGuid(), inSchemeA, null, 4, 10_000, 12, new HashSet<Guid>());
        DiscountLine b = new(Guid.NewGuid(), inSchemeB, null, 10, 10_000, 15, new HashSet<Guid>());
        DiscountLine other = new(Guid.NewGuid(), outsider, null, 100, 10_000, 10, new HashSet<Guid>());
        DiscountLine unknownPack = new(Guid.NewGuid(), inSchemeB, null, 100, 10_000, 0, new HashSet<Guid>());

        Assert.Equal(0, EvaluateDetailed(discount, [a, other]).DiscountMinorUnits);
        Assert.Equal(0, EvaluateDetailed(discount, [a, unknownPack]).DiscountMinorUnits);
        Assert.True(EvaluateDetailed(discount, [a, b]).DiscountMinorUnits > 0);
    }

    [Fact]
    public void Carton_tier_does_not_apply_when_packaging_is_unknown()
    {
        Discount discount = CartonScheme();
        var product = Guid.NewGuid();
        DiscountTier tier = VolumeTierFixtures.Percent(discount.Id, 0.20m, null, 10, 1, VolumeCalculationBasis.Carton, product);
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);
        Assert.False(VolumeTierEligibilityEvaluator.Evaluate(
            discount.Id,
            tier,
            [new DiscountLine(Guid.NewGuid(), product, null, 100, 10_000, 0, new HashSet<Guid>())]).IsEligible);
        Assert.Null(tier.FirstPiecesForMinimum(0));

        DiscountLine line = new(Guid.NewGuid(), product, null, 100, 10_000, 0, new HashSet<Guid>());
        Assert.Equal(0, EvaluateDetailed(discount, [line]).DiscountMinorUnits);
    }

    [Fact]
    public void A_carton_tier_uses_each_products_actual_pack_size_in_the_shared_sum()
    {
        Discount discount = CartonScheme();
        var smallId = Guid.NewGuid();
        var largeId = Guid.NewGuid();
        DiscountTier tier = VolumeTierFixtures.Percent(discount.Id, 0.20m, null, 10, 1, VolumeCalculationBasis.Carton, smallId, largeId);
        Assert.True(discount.ReplaceTiers([tier]).IsSuccess);

        DiscountLine smallPack = new(Guid.NewGuid(), smallId, null, 2, 10_000, 12, new HashSet<Guid>());
        DiscountLine largePack = new(Guid.NewGuid(), largeId, null, 2, 10_000, 24, new HashSet<Guid>());
        Assert.Equal(4_000, EvaluateDetailed(discount, [smallPack, largePack]).DiscountMinorUnits);
        Assert.Equal(5, tier.FirstPiecesForMinimum(24));
    }

    [Fact]
    public void Exact_fraction_sum_accepts_one_carton_without_display_rounding()
    {
        (BigInteger num, BigInteger den) = PositiveFractionMath.Sum([(4, 12), (10, 15)]);
        Assert.Equal(0, PositiveFractionMath.Compare(num, den, 1.00m));
        Assert.Equal(1.00m, PositiveFractionMath.ToDisplayDecimal(num, den, 100));

        (BigInteger shortNum, BigInteger shortDen) = PositiveFractionMath.Sum([(4, 12), (9, 15)]);
        Assert.True(PositiveFractionMath.Compare(shortNum, shortDen, 1.00m) < 0);
    }

    [Fact]
    public void Carton_ladder_exposes_next_tier_percent_as_target_reward()
    {
        Discount discount = CartonScheme();
        var product = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 1m, 3m, 4m, 1, VolumeCalculationBasis.Carton, product),
            VolumeTierFixtures.Percent(discount.Id, 6m, null, 8m, 2, VolumeCalculationBasis.Carton, product)
        ]).IsSuccess);

        LadderProgress? progress = VolumeIndependentProgressPolicy.Summarize(
            VolumeTierFixtures.Candidate(discount),
            [new DiscountLine(Guid.NewGuid(), product, null, 24, 1_000, 12, new HashSet<Guid>())]);
        Assert.NotNull(progress);
        Assert.True(progress.IsActive);
        Assert.Equal("4٪", progress.ActiveLabel);
        Assert.Equal("8٪", progress.TargetReward);
        Assert.True(progress.RemainingQuantity > 0);
    }

    [Fact]
    public void Aggregate_progress_uses_shared_share_not_per_product_pieces()
    {
        Discount discount = CartonScheme();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 1.00m, null, 3, 1, VolumeCalculationBasis.Carton, firstId, secondId)
        ]).IsSuccess);

        LadderProgress? incomplete = VolumeIndependentProgressPolicy.Summarize(
            VolumeTierFixtures.Candidate(discount),
            [
                new DiscountLine(Guid.NewGuid(), firstId, null, 4, 12_000, 12, new HashSet<Guid>()),
                new DiscountLine(Guid.NewGuid(), secondId, null, 9, 15_000, 15, new HashSet<Guid>())
            ]);
        Assert.NotNull(incomplete);
        Assert.False(incomplete.IsActive);
        Assert.Equal(DiscountProgressMetrics.CartonShare, incomplete.Metric);
        Assert.Equal(933, incomplete.CountedQuantity);

        LadderProgress? complete = VolumeIndependentProgressPolicy.Summarize(
            VolumeTierFixtures.Candidate(discount),
            [
                new DiscountLine(Guid.NewGuid(), firstId, null, 4, 12_000, 12, new HashSet<Guid>()),
                new DiscountLine(Guid.NewGuid(), secondId, null, 10, 15_000, 15, new HashSet<Guid>())
            ]);
        Assert.NotNull(complete);
        Assert.True(complete.IsActive);
        Assert.Equal(1000, complete.CountedQuantity);
    }

    [Fact]
    public void Piece_rounded_bounds_still_apply_to_single_product_helpers()
    {
        Discount discount = CartonScheme();
        var product = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 0.125m, 0.125m, 10, 1, VolumeCalculationBasis.Carton, product)
        ]).IsSuccess);

        Assert.Equal(0, Evaluate(discount, product, 1));
        Assert.Equal(0, Evaluate(discount, product, 2));
        Assert.Equal(0, Evaluate(discount, product, 3));
    }

    [Fact]
    public void Carton_percent_engine_uses_exact_share_for_open_max_tiers()
    {
        Discount discount = CartonScheme();
        var product = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 0.125m, null, 10, 1, VolumeCalculationBasis.Carton, product)
        ]).IsSuccess);

        Assert.Equal(0, Evaluate(discount, product, 1));
        Assert.Equal(2_000, Evaluate(discount, product, 2));
        Assert.Equal(3_000, Evaluate(discount, product, 3));
    }

    [Fact]
    public void Tier_rejects_reversed_and_unbounded_empty_bounds()
    {
        Assert.True(VolumeTierFixtures.Create(Guid.NewGuid(), 0.50m, 0.25m, VolumeTierRewardKind.Percent, 10, null, [], 1, VolumeCalculationBasis.Carton, [Guid.NewGuid()]).IsFailure);
        Assert.True(VolumeTierFixtures.Create(Guid.NewGuid(), 0, null, VolumeTierRewardKind.Percent, 10, null, [], 1, VolumeCalculationBasis.Carton, [Guid.NewGuid()]).IsFailure);
        Assert.True(VolumeTierFixtures.Create(Guid.NewGuid(), 0.25m, null, VolumeTierRewardKind.Percent, 10, null, [], 1, VolumeCalculationBasis.Carton, [Guid.NewGuid()]).IsSuccess);
    }

    [Fact]
    public void Three_thirds_reach_one_carton_in_the_engine()
    {
        Discount discount = CartonScheme();
        Guid[] products = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 1m, 1m, 10m, 1, VolumeCalculationBasis.Carton, products)
        ]).IsSuccess);
        DiscountLine[] lines = [.. products.Select(product => new DiscountLine(Guid.NewGuid(), product, null, 4, 1000, 12, new HashSet<Guid>()))];
        Assert.Equal(1200, EvaluateDetailed(discount, lines).DiscountMinorUnits);
    }

    [Fact]
    public void Repeated_product_uses_each_lines_pack_and_does_not_pool_other_branches()
    {
        Discount discount = CartonScheme();
        var product = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 1m, 1m, 10m, 1, VolumeCalculationBasis.Carton, product)
        ]).IsSuccess);
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        DiscountLine first = new(Guid.NewGuid(), product, vendor, 4, 1000, 12, new HashSet<Guid>(), branch);
        DiscountLine second = first with { ItemId = Guid.NewGuid(), Quantity = 10, PiecesPerCarton = 15 };
        DiscountLine unknown = first with { ItemId = Guid.NewGuid(), Quantity = 7, PiecesPerCarton = 0 };
        DiscountLine otherBranch = first with { ItemId = Guid.NewGuid(), VendorBranchId = Guid.NewGuid() };

        Assert.Equal(0, EvaluateDetailed(discount, [unknown, first, otherBranch]).DiscountMinorUnits);
        Assert.Equal(0, EvaluateDetailed(discount, [unknown, first, second, otherBranch]).DiscountMinorUnits);
        DiscountLine secondSamePack = first with { ItemId = Guid.NewGuid(), Quantity = 8 };
        DiscountEvaluation result = EvaluateDetailed(discount, [first, secondSamePack, otherBranch]);
        Assert.Equal(1200, result.DiscountMinorUnits);
        Assert.DoesNotContain(Assert.Single(result.Applied).Allocations, line => line.ItemId == otherBranch.ItemId);
        Assert.Equal(result.DiscountMinorUnits,
            EvaluateDetailed(discount, [otherBranch, secondSamePack, first]).DiscountMinorUnits);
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
        var product = Guid.NewGuid();
        decimal bound = boundUnits / 10000m;
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, bound, bound, 10m, 1, VolumeCalculationBasis.Carton, product)
        ]).IsSuccess);
        DiscountLine line = new(Guid.NewGuid(), product, null, quantity, 1000, 10000, new HashSet<Guid>());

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
        Guid[] products = [.. sizes.Select(_ => Guid.NewGuid())];
        DiscountTier firstTier = VolumeTierFixtures.Percent(discount.Id, 1.75m, null, 10m, 1, VolumeCalculationBasis.Carton, products);
        DiscountTier secondTier = VolumeTierFixtures.Percent(discount.Id, 2m, null, 20m, 2, VolumeCalculationBasis.Carton, products);
        Assert.True(discount.ReplaceTiers([firstTier, secondTier]).IsSuccess);
        DiscountLine[] lines = [.. sizes.Select((size, index) =>
            new DiscountLine(Guid.NewGuid(), products[index], null, 1, 1000, size, new HashSet<Guid>()))];

        for (int order = 0; order < 2; order++)
        {
            (BigInteger actualNumerator, BigInteger actualDenominator) =
                PositiveFractionMath.Sum(lines.Select(line => (line.Quantity, line.PiecesPerCarton)));
            Assert.Equal(numerator, actualNumerator);
            Assert.Equal(denominator, actualDenominator);
            Assert.Equal(lines.Length * 100L, EvaluateDetailed(discount, lines).DiscountMinorUnits);
            LadderProgress progress = Assert.IsType<LadderProgress>(VolumeIndependentProgressPolicy.Summarize(
                VolumeTierFixtures.Candidate(discount), lines));
            Assert.True(progress.IsActive);
            Assert.Equal(milliCartons, progress.CountedQuantity);
            Assert.Equal(2000, progress.TargetQuantity);
            Array.Reverse(lines);
        }
    }

    [Fact]
    public void Fixed_amount_pools_carton_share_like_percent_and_splits_by_line_base()
    {
        Discount discount = CartonFixedScheme(50_000m);
        var sixtyId = Guid.NewGuid();
        var fortyId = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Fixed(discount.Id, 1.00m, null, 50_000m, 1, VolumeCalculationBasis.Carton, sixtyId, fortyId)
        ]).IsSuccess);

        DiscountLine sixty = new(Guid.NewGuid(), sixtyId, null, 6, 10_000, 12, new HashSet<Guid>());
        DiscountLine forty = new(Guid.NewGuid(), fortyId, null, 10, 4_000, 20, new HashSet<Guid>());
        DiscountEvaluation result = EvaluateDetailed(discount, [sixty, forty]);
        Assert.Equal(50_000, result.DiscountMinorUnits);
        IReadOnlyList<DiscountAllocation> allocations = Assert.Single(result.Applied).Allocations;
        Assert.Equal(30_000, Assert.Single(allocations, x => x.ItemId == sixty.ItemId).AmountMinorUnits);
        Assert.Equal(20_000, Assert.Single(allocations, x => x.ItemId == forty.ItemId).AmountMinorUnits);

        DiscountLine shortForty = forty with { ItemId = Guid.NewGuid(), Quantity = 9 };
        Assert.Equal(0, EvaluateDetailed(discount, [sixty, shortForty]).DiscountMinorUnits);
    }

    [Fact]
    public void Twenty_two_carton_sizes_sum_exactly_and_do_not_overflow()
    {
        int[] sizes = [.. Enumerable.Range(2, 22)];
        Assert.Equal(22, sizes.Distinct().Count());

        DiscountLine[] oneEach =
        [
            .. sizes.Select(size => new DiscountLine(
                Guid.NewGuid(),
                Guid.NewGuid(),
                null,
                size,
                10_000,
                size,
                new HashSet<Guid>()))
        ];
        VolumeTierMetric full = VolumeTierMetricCalculator.Measure(
            VolumeTierFixtures.Percent(Guid.NewGuid(), 22m, null, 5m, 1, VolumeCalculationBasis.Carton, [.. oneEach.Select(line => line.ProductId)]),
            oneEach);
        Assert.True(full.IsValid);
        Assert.Equal(0, full.CompareTo(22m));
        Assert.Equal(1, full.CompareTo(21.999m));

        DiscountLine[] huge =
        [
            .. sizes.Select(size => new DiscountLine(
                Guid.NewGuid(),
                Guid.NewGuid(),
                null,
                int.MaxValue,
                1,
                size,
                new HashSet<Guid>()))
        ];
        VolumeTierMetric overflow = VolumeTierMetricCalculator.Measure(
            VolumeTierFixtures.Percent(Guid.NewGuid(), 1m, null, 5m, 1, VolumeCalculationBasis.Carton, [.. huge.Select(line => line.ProductId)]),
            huge);
        Assert.True(overflow.IsValid);
        (System.Numerics.BigInteger numerator, System.Numerics.BigInteger denominator) =
            OrderPro.BuildingBlocks.Domain.PositiveFractionMath.Sum(huge.Select(line => (line.Quantity, line.PiecesPerCarton)));
        Assert.Equal(numerator, overflow.CartonNumerator);
        Assert.Equal(denominator, overflow.CartonDenominator);
        Assert.True(numerator > int.MaxValue);
        Assert.Equal(1, overflow.CompareTo(1m));
    }

    [Fact]
    public void Fixed_amount_six_of_twelve_plus_twelve_of_twenty_four_is_one_carton()
    {
        Discount discount = CartonFixedScheme(40_000m);
        var twelveId = Guid.NewGuid();
        var twentyFourId = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Fixed(discount.Id, 1.00m, null, 40_000m, 1, VolumeCalculationBasis.Carton, twelveId, twentyFourId)
        ]).IsSuccess);

        DiscountLine twelvePack = new(Guid.NewGuid(), twelveId, null, 6, 10_000, 12, new HashSet<Guid>());
        DiscountLine twentyFourPack = new(Guid.NewGuid(), twentyFourId, null, 12, 10_000, 24, new HashSet<Guid>());
        DiscountEvaluation result = EvaluateDetailed(discount, [twelvePack, twentyFourPack]);
        Assert.Equal(40_000, result.DiscountMinorUnits);
        AppliedDiscount applied = Assert.Single(result.Applied);
        Assert.Equal(40_000, applied.AppliedTierFixedAmountMinorUnits);
        Assert.Equal(40_000, applied.Allocations.Sum(allocation => allocation.AmountMinorUnits));
    }

    [Fact]
    public void Fixed_amount_uses_only_the_active_tier_value_not_a_sum_of_tiers()
    {
        Discount discount = CartonFixedScheme(10_000m);
        var product = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Fixed(discount.Id, 1.00m, 1.99m, 50_000m, 1, VolumeCalculationBasis.Carton, product),
            VolumeTierFixtures.Fixed(discount.Id, 2.00m, null, 80_000m, 2, VolumeCalculationBasis.Carton, product)
        ]).IsSuccess);

        DiscountLine line = new(Guid.NewGuid(), product, null, 24, 10_000, 12, new HashSet<Guid>());
        Assert.Equal(80_000, EvaluateDetailed(discount, [line]).DiscountMinorUnits);
    }

    [Fact]
    public void Fixed_amount_ignores_other_branch_and_outside_scheme_products()
    {
        Discount discount = CartonFixedScheme(50_000m);
        var inSchemeA = Guid.NewGuid();
        var inSchemeB = Guid.NewGuid();
        var outsider = Guid.NewGuid();
        var branch = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Fixed(discount.Id, 1.00m, null, 50_000m, 1, VolumeCalculationBasis.Carton, inSchemeA, inSchemeB)
        ]).IsSuccess);

        DiscountLine a = new(Guid.NewGuid(), inSchemeA, null, 6, 10_000, 12, new HashSet<Guid>(), branch);
        DiscountLine b = new(Guid.NewGuid(), inSchemeB, null, 10, 4_000, 20, new HashSet<Guid>(), branch);
        DiscountLine otherBranch = a with { ItemId = Guid.NewGuid(), VendorBranchId = Guid.NewGuid() };
        DiscountLine outside = new(Guid.NewGuid(), outsider, null, 100, 10_000, 10, new HashSet<Guid>(), branch);

        Assert.Equal(0, EvaluateDetailed(discount, [a, otherBranch, outside]).DiscountMinorUnits);
        DiscountEvaluation complete = EvaluateDetailed(discount, [a, b, otherBranch, outside]);
        Assert.Equal(50_000, complete.DiscountMinorUnits);
        DiscountAllocation[] granted =
        [
            .. Assert.Single(complete.Applied).Allocations.Where(allocation => allocation.AmountMinorUnits > 0)
        ];
        Assert.Equal(2, granted.Length);
        Assert.DoesNotContain(granted, allocation => allocation.ItemId == otherBranch.ItemId);
        Assert.DoesNotContain(granted, allocation => allocation.ItemId == outside.ItemId);
    }

    [Fact]
    public void Volume_without_tiers_awards_nothing()
    {
        Discount discount = CartonFixedScheme(40_000m);
        Assert.Empty(discount.Tiers);
        DiscountLine first = new(Guid.NewGuid(), Guid.NewGuid(), null, 6, 10_000, 12, new HashSet<Guid>());
        DiscountLine second = new(Guid.NewGuid(), Guid.NewGuid(), null, 10, 4_000, 20, new HashSet<Guid>());
        Assert.Equal(0, EvaluateDetailed(discount, [first, second]).DiscountMinorUnits);
    }

    [Fact]
    public void Carton_basis_does_not_also_require_an_amount_bound()
    {
        Discount discount = CartonFixedScheme(50_000m);
        var product = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Fixed(discount.Id, 1.00m, null, 50_000m, 1, VolumeCalculationBasis.Carton, product)
        ]).IsSuccess);

        DiscountLine oneCarton = new(Guid.NewGuid(), product, null, 12, 5_000, 12, new HashSet<Guid>());
        Assert.Equal(50_000, EvaluateDetailed(discount, [oneCarton]).DiscountMinorUnits);
    }

    [Fact]
    public void Fixed_and_percent_select_the_same_aggregate_tier_for_shared_share()
    {
        Discount percent = CartonScheme();
        Discount fixedAmount = CartonFixedScheme(50_000m);
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        Assert.True(percent.ReplaceTiers([
            VolumeTierFixtures.Percent(percent.Id, 1.00m, null, 10m, 1, VolumeCalculationBasis.Carton, firstId, secondId)
        ]).IsSuccess);
        Assert.True(fixedAmount.ReplaceTiers([
            VolumeTierFixtures.Fixed(fixedAmount.Id, 1.00m, null, 50_000m, 1, VolumeCalculationBasis.Carton, firstId, secondId)
        ]).IsSuccess);

        DiscountLine a = new(Guid.NewGuid(), firstId, null, 6, 10_000, 12, new HashSet<Guid>());
        DiscountLine b = new(Guid.NewGuid(), secondId, null, 10, 4_000, 20, new HashSet<Guid>());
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
        var product = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 0.50m, 0.99m, 3m, 1, VolumeCalculationBasis.Carton, product),
            VolumeTierFixtures.Percent(discount.Id, 1.00m, null, 5m, 2, VolumeCalculationBasis.Carton, product)
        ]).IsSuccess);

        DiscountLine line = new(Guid.NewGuid(), product, null, 12, 10_000, 12, new HashSet<Guid>());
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
        var product = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 0.50m, null, 10m, 1, VolumeCalculationBasis.Carton, product)
        ]).IsSuccess);

        DiscountLine line = new(Guid.NewGuid(), product, null, 6, 10_000, 12, new HashSet<Guid>());
        DiscountEvaluation result = EvaluateDetailed(discount, [line]);
        Assert.Equal(6_000, result.DiscountMinorUnits);
        Assert.Equal(6_000, Assert.Single(result.Applied).Allocations.Sum(x => x.AmountMinorUnits));
    }

    [Fact]
    public void Three_of_twenty_four_alone_is_one_eighth_carton_tier()
    {
        Discount discount = CartonScheme();
        var product = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Percent(discount.Id, 0.125m, 0.125m, 8m, 1, VolumeCalculationBasis.Carton, product)
        ]).IsSuccess);

        DiscountLine line = new(Guid.NewGuid(), product, null, 3, 10_000, 24, new HashSet<Guid>());
        Assert.Equal(2_400, EvaluateDetailed(discount, [line]).DiscountMinorUnits);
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
        Discount discount = created.Value;
        var product = Guid.NewGuid();
        Assert.True(discount.ReplaceTiers([
            VolumeTierFixtures.Fixed(discount.Id, 1.00m, null, 50_000m, 1, VolumeCalculationBasis.Carton, product)
        ]).IsSuccess);

        DiscountLine line = new(Guid.NewGuid(), product, null, 12, 10_000, 12, new HashSet<Guid>());
        DiscountEvaluation result = EvaluateDetailed(discount, [line]);
        AppliedDiscount applied = Assert.Single(result.Applied);
        Assert.Equal(30_000, result.DiscountMinorUnits);
        Assert.Equal(30_000, applied.AmountMinorUnits);
        Assert.Equal(30_000, applied.AppliedTierFixedAmountMinorUnits);
    }

    private static Discount CartonScheme()
    {
        Result<Discount> created = Discount.Create("carton-volume", "CARTONVOL", DiscountCategory.Volume,
            PromotionValueKind.Percent, 50m, 0, 0, 0, false, false, 1, 0, null, null, At);
        Assert.True(created.IsSuccess);
        return created.Value;
    }

    private static Discount CartonFixedScheme(decimal value)
    {
        Result<Discount> created = Discount.Create("carton-fixed", "CARTONFIX", DiscountCategory.Volume,
            PromotionValueKind.Fixed, value, 0, 0, 0, false, false, 0, 0, null, null, At);
        Assert.True(created.IsSuccess);
        return created.Value;
    }

    private static long Evaluate(Discount discount, Guid productId, int quantity)
    {
        DiscountLine line = new(Guid.NewGuid(), productId, null, quantity, 10_000, 12, new HashSet<Guid>());
        return EvaluateDetailed(discount, [line]).DiscountMinorUnits;
    }

    private static DiscountEvaluation EvaluateDetailed(Discount discount, IReadOnlyList<DiscountLine> lines)
    {
        Result<DiscountEvaluation> result = DiscountEngine.Evaluate(
            lines,
            new DiscountAudience(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []),
            [VolumeTierFixtures.Candidate(discount)],
            At);
        Assert.True(result.IsSuccess);
        return result.Value;
    }
}
