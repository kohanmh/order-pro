using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class CartonVolumeDiscountTests
{
    private static readonly DateTime At = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("0.25")]
    [InlineData("1/4")]
    [InlineData("۰٫۲۵")]
    [InlineData("۱/۴")]
    [InlineData("0.250")]
    [InlineData("2/8")]
    public void Fraction_spellings_normalize_to_the_same_exact_value(string text)
    {
        Assert.True(FractionQuantity.TryParse(text, out FractionQuantity value));
        Assert.Equal(1, value.Numerator);
        Assert.Equal(4, value.Denominator);
        Assert.Equal("1/4", value.ToString());
    }

    [Fact]
    public void Fraction_one_third_stays_exact_and_point_3333_is_a_different_value()
    {
        Assert.True(FractionQuantity.TryParse("1/3", out FractionQuantity third));
        Assert.True(FractionQuantity.TryParse("0.3333", out FractionQuantity approx));

        Assert.Equal("1/3", third.ToString());
        Assert.Equal(3333, approx.Numerator);
        Assert.Equal(10_000, approx.Denominator);
        Assert.True(approx < third);
    }

    [Theory]
    [InlineData("1/0")]
    [InlineData("-1/2")]
    [InlineData("-0.5")]
    [InlineData("abc")]
    [InlineData("1/2/3")]
    [InlineData("1.2.3")]
    [InlineData("")]
    [InlineData("1000000001")]
    [InlineData("1/1000000001")]
    public void Fraction_rejects_invalid_or_unsafe_input(string text) =>
        Assert.False(FractionQuantity.TryParse(text, out _));

    [Fact]
    public void Carton_tier_rejects_reversed_range_and_unbounded_empty_tier()
    {
        Assert.True(FractionQuantity.TryParse("1/2", out FractionQuantity half));
        Assert.True(FractionQuantity.TryParse("1/5", out FractionQuantity fifth));

        Assert.True(DiscountTier.CreateCarton(Guid.NewGuid(), half, fifth, 0, 0, 10m).IsFailure);
        Assert.True(DiscountTier.CreateCarton(Guid.NewGuid(), null, null, 0, 0, 10m).IsFailure);
        Assert.True(DiscountTier.CreateCarton(Guid.NewGuid(), fifth, half, 0, 0, 10m).IsSuccess);
        Assert.True(DiscountTier.CreateCarton(Guid.NewGuid(), fifth, null, 0, 0, 10m).IsSuccess);
    }

    [Fact]
    public void Fifth_of_a_carton_applies_per_pack_size()
    {
        Discount scheme = CartonScheme(tierValue: 10m, min: "1/5");

        // 12-piece carton: 2 pieces are below 1/5, 3 pieces reach it.
        Assert.Equal(0, Evaluate(scheme, Line(quantity: 2, piecesPerCarton: 12)));
        Assert.Equal(3_000, Evaluate(scheme, Line(quantity: 3, unitPrice: 10_000, piecesPerCarton: 12)));

        // 24-piece carton: 4 pieces are below 1/5, 5 pieces reach it.
        Assert.Equal(0, Evaluate(scheme, Line(quantity: 4, piecesPerCarton: 24)));
        Assert.Equal(5_000, Evaluate(scheme, Line(quantity: 5, unitPrice: 10_000, piecesPerCarton: 24)));
    }

    [Fact]
    public void Fractional_maximum_keeps_only_quantities_inside_the_range()
    {
        Discount scheme = CartonScheme(tierValue: 10m, min: "1/5", max: "1/2");

        Assert.Equal(0, Evaluate(scheme, Line(quantity: 2, piecesPerCarton: 12)));
        Assert.Equal(3_000, Evaluate(scheme, Line(quantity: 3, unitPrice: 10_000, piecesPerCarton: 12)));
        Assert.Equal(6_000, Evaluate(scheme, Line(quantity: 6, unitPrice: 10_000, piecesPerCarton: 12)));
        Assert.Equal(0, Evaluate(scheme, Line(quantity: 7, piecesPerCarton: 12)));
    }

    [Fact]
    public void Half_cartons_of_two_products_never_combine_but_same_product_lines_do()
    {
        Discount scheme = CartonScheme(tierValue: 10m, min: "1/1");
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        // 6/12 of product A plus 12/24 of product B is not one carton of anything.
        long mixed = EvaluateMany(
            scheme,
            [
                Line(productId: first, quantity: 6, unitPrice: 10_000, piecesPerCarton: 12),
                Line(productId: second, quantity: 12, unitPrice: 10_000, piecesPerCarton: 24)
            ]);
        Assert.Equal(0, mixed);

        // Two eligible lines of the same product are summed (6 + 6 = one 12-carton).
        long sameProduct = EvaluateMany(
            scheme,
            [
                Line(productId: first, quantity: 6, unitPrice: 10_000, piecesPerCarton: 12),
                Line(productId: first, quantity: 6, unitPrice: 10_000, piecesPerCarton: 12)
            ]);
        Assert.Equal(12_000, sameProduct);
    }

    [Fact]
    public void Lines_outside_the_scheme_scope_do_not_count_toward_the_carton()
    {
        var scoped = Guid.NewGuid();
        var other = Guid.NewGuid();
        Discount scheme = CartonScheme(tierValue: 10m, min: "1/1");

        long evaluation = EvaluateMany(
            scheme,
            [
                Line(productId: scoped, quantity: 6, unitPrice: 10_000, piecesPerCarton: 12),
                Line(productId: other, quantity: 24, unitPrice: 10_000, piecesPerCarton: 24)
            ],
            productIds: new HashSet<Guid> { scoped });

        Assert.Equal(0, evaluation);
    }

    [Fact]
    public void Percent_applies_to_every_unit_once_the_carton_is_reached()
    {
        Discount scheme = CartonScheme(tierValue: 3m, min: "1/1");

        // 3% from one carton, 18 pieces of a 12-carton: 3% of all 18 units.
        long discount = Evaluate(scheme, Line(quantity: 18, unitPrice: 10_000, piecesPerCarton: 12));
        Assert.Equal(5_400, discount);
    }

    [Fact]
    public void Quantity_above_the_tier_maximum_gets_no_tier()
    {
        Discount scheme = CartonScheme(tierValue: 3m, min: "1/1", max: "1/1");

        Assert.Equal(0, Evaluate(scheme, Line(quantity: 18, unitPrice: 10_000, piecesPerCarton: 12)));
        Assert.Equal(3_600, Evaluate(scheme, Line(quantity: 12, unitPrice: 10_000, piecesPerCarton: 12)));
    }

    [Fact]
    public void Fixed_tier_amount_is_granted_once_not_per_product()
    {
        Discount scheme = CartonScheme(
            tierValue: 5_000m,
            min: "1/5",
            valueKind: PromotionValueKind.Fixed);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        DiscountEvaluation evaluation = EvaluateDetailed(
            scheme,
            [
                Line(productId: first, quantity: 3, unitPrice: 10_000, piecesPerCarton: 12),
                Line(productId: second, quantity: 5, unitPrice: 10_000, piecesPerCarton: 24)
            ]);

        AppliedDiscount applied = Assert.Single(evaluation.Applied);
        Assert.Equal(5_000, applied.AmountMinorUnits);
        Assert.Equal(5_000, applied.Allocations.Sum(x => x.AmountMinorUnits));
    }

    [Fact]
    public void Percent_carton_keeps_each_product_tier_amount_on_its_own_lines()
    {
        // Regression: equal line bases must not average different carton tiers.
        // A: 12 pcs / 12 ppc @ 2_000 → 24_000 base → 10% = 2_400
        // B: 24 pcs / 12 ppc @ 1_000 → 24_000 base → 20% = 4_800
        Discount scheme = CartonScheme(tiers:
        [
            ("1/1", "1/1", 10m),
            ("2/1", null, 20m)
        ]);
        var productA = Guid.NewGuid();
        var productB = Guid.NewGuid();
        DiscountLine lineA = Line(productId: productA, quantity: 12, unitPrice: 2_000, piecesPerCarton: 12);
        DiscountLine lineB = Line(productId: productB, quantity: 24, unitPrice: 1_000, piecesPerCarton: 12);

        DiscountEvaluation evaluation = EvaluateDetailed(scheme, [lineA, lineB]);
        AppliedDiscount applied = Assert.Single(evaluation.Applied);

        Assert.Equal(7_200, evaluation.DiscountMinorUnits);
        Assert.Equal(7_200, applied.AmountMinorUnits);
        Assert.Equal(7_200, applied.Allocations.Sum(x => x.AmountMinorUnits));
        Assert.Equal(2_400, applied.Allocations.Single(x => x.ItemId == lineA.ItemId).AmountMinorUnits);
        Assert.Equal(4_800, applied.Allocations.Single(x => x.ItemId == lineB.ItemId).AmountMinorUnits);
    }

    [Fact]
    public void Percent_carton_splits_one_product_amount_only_across_its_own_lines()
    {
        Discount scheme = CartonScheme(tierValue: 10m, min: "1/1");
        var productId = Guid.NewGuid();
        DiscountLine first = Line(productId: productId, quantity: 6, unitPrice: 2_000, piecesPerCarton: 12);
        DiscountLine second = Line(productId: productId, quantity: 6, unitPrice: 2_000, piecesPerCarton: 12);

        DiscountEvaluation evaluation = EvaluateDetailed(scheme, [first, second]);
        AppliedDiscount applied = Assert.Single(evaluation.Applied);

        Assert.Equal(2_400, evaluation.DiscountMinorUnits);
        Assert.Equal(1_200, applied.Allocations.Single(x => x.ItemId == first.ItemId).AmountMinorUnits);
        Assert.Equal(1_200, applied.Allocations.Single(x => x.ItemId == second.ItemId).AmountMinorUnits);
    }

    [Fact]
    public void Percent_carton_scheme_cap_scales_products_without_crossing_tiers()
    {
        // MaximumDiscountAmount = 3_600 → scale intended 2400:4800 → 1200:2400
        Result<Discount> capped = Discount.Create(
            "carton-cap",
            "CARTONCAP",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            50m,
            0,
            3_600m,
            0,
            false,
            false,
            1,
            0,
            null,
            null,
            At);
        Assert.True(capped.IsSuccess);
        capped.Value.ConfigureMethodAndUnit(null, DiscountQuantityUnit.Box);
        Assert.True(FractionQuantity.TryParse("1/1", out FractionQuantity one));
        Assert.True(FractionQuantity.TryParse("2/1", out FractionQuantity two));
        Result<DiscountTier> tier10 = DiscountTier.CreateCarton(capped.Value.Id, one, one, 0, 0, 10m);
        Result<DiscountTier> tier20 = DiscountTier.CreateCarton(capped.Value.Id, two, null, 0, 0, 20m);
        Assert.True(tier10.IsSuccess);
        Assert.True(tier20.IsSuccess);
        Assert.True(capped.Value.ReplaceTiers([tier10.Value, tier20.Value]).IsSuccess);

        var productA = Guid.NewGuid();
        var productB = Guid.NewGuid();
        DiscountLine lineA = Line(productId: productA, quantity: 12, unitPrice: 2_000, piecesPerCarton: 12);
        DiscountLine lineB = Line(productId: productB, quantity: 24, unitPrice: 1_000, piecesPerCarton: 12);

        DiscountEvaluation evaluation = EvaluateDetailed(capped.Value, [lineA, lineB]);
        AppliedDiscount applied = Assert.Single(evaluation.Applied);

        Assert.Equal(3_600, evaluation.DiscountMinorUnits);
        Assert.Equal(3_600, applied.Allocations.Sum(x => x.AmountMinorUnits));
        Assert.Equal(1_200, applied.Allocations.Single(x => x.ItemId == lineA.ItemId).AmountMinorUnits);
        Assert.Equal(2_400, applied.Allocations.Single(x => x.ItemId == lineB.ItemId).AmountMinorUnits);
    }

    [Fact]
    public void Prior_discount_does_not_move_unused_carton_share_to_another_product_tier()
    {
        Result<Discount> carton = Discount.Create(
            "carton-second",
            "CARTON2",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            50m,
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
        Assert.True(carton.IsSuccess);
        carton.Value.ConfigureMethodAndUnit(null, DiscountQuantityUnit.Box);
        Assert.True(FractionQuantity.TryParse("1/1", out FractionQuantity one));
        Assert.True(FractionQuantity.TryParse("2/1", out FractionQuantity two));
        Result<DiscountTier> tier10 = DiscountTier.CreateCarton(carton.Value.Id, one, one, 0, 0, 10m);
        Result<DiscountTier> tier20 = DiscountTier.CreateCarton(carton.Value.Id, two, null, 0, 0, 20m);
        Assert.True(tier10.IsSuccess && tier20.IsSuccess);
        Assert.True(carton.Value.ReplaceTiers([tier10.Value, tier20.Value]).IsSuccess);

        var productA = Guid.NewGuid();
        var productB = Guid.NewGuid();
        DiscountLine lineA = Line(productId: productA, quantity: 12, unitPrice: 2_000, piecesPerCarton: 12);
        DiscountLine lineB = Line(productId: productB, quantity: 24, unitPrice: 1_000, piecesPerCarton: 12);

        // Product fixed is per unit: 2_000 × 12 = 24_000 exhausts A completely.
        Result<Discount> exhaustA = Discount.Create(
            "exhaust-a",
            "EXHAUSTA",
            DiscountCategory.Product,
            PromotionValueKind.Fixed,
            2_000m,
            0,
            0,
            0,
            false,
            false,
            20,
            0,
            null,
            null,
            At);
        Assert.True(exhaustA.IsSuccess);

        DiscountCandidate exhaustCandidate = new(
            exhaustA.Value,
            new HashSet<Guid> { productA },
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            []);
        DiscountEvaluation evaluation = EvaluateDetailed(
            [exhaustCandidate, Candidate(carton.Value)],
            [lineA, lineB]);

        AppliedDiscount cartonApplied = Assert.Single(evaluation.Applied, x => x.DiscountId == carton.Value.Id);
        long aShare = cartonApplied.Allocations.Single(x => x.ItemId == lineA.ItemId).AmountMinorUnits;
        long bShare = cartonApplied.Allocations.Single(x => x.ItemId == lineB.ItemId).AmountMinorUnits;

        // A has no remaining capacity; intended A share must not spill onto B's 20% tier.
        Assert.Equal(0, aShare);
        Assert.Equal(4_800, bShare);
        Assert.Equal(4_800, cartonApplied.AmountMinorUnits);
        Assert.Equal(cartonApplied.AmountMinorUnits, cartonApplied.Allocations.Sum(x => x.AmountMinorUnits));
    }

    [Fact]
    public void Highest_reached_fraction_wins_tier_selection()
    {
        Discount scheme = CartonScheme(tiers:
        [
            ("1/5", null, 5m),
            ("1/2", null, 10m)
        ]);

        Assert.Equal(1_500, Evaluate(scheme, Line(quantity: 3, unitPrice: 10_000, piecesPerCarton: 12)));
        Assert.Equal(6_000, Evaluate(scheme, Line(quantity: 6, unitPrice: 10_000, piecesPerCarton: 12)));
    }

    [Fact]
    public void Unknown_packaging_blocks_only_the_carton_scheme()
    {
        Discount carton = CartonScheme(tierValue: 10m, min: "1/5");
        Discount piece = PieceScheme();

        // PiecesPerCarton = 0 (unknown) must not qualify even with many pieces.
        Assert.Equal(0, Evaluate(carton, Line(quantity: 100, unitPrice: 10_000, piecesPerCarton: 0)));

        DiscountEvaluation evaluation = EvaluateDetailed(
            [Candidate(carton), Candidate(piece)],
            [Line(quantity: 100, unitPrice: 10_000, piecesPerCarton: 0)]);
        AppliedDiscount applied = Assert.Single(evaluation.Applied);
        Assert.Equal(piece.Id, applied.DiscountId);
    }

    [Fact]
    public void First_qualifying_quantity_is_the_exact_ceiling()
    {
        Assert.True(FractionQuantity.TryParse("1/5", out FractionQuantity fifth));
        Assert.True(FractionQuantity.TryParse("1/3", out FractionQuantity third));

        Assert.Equal(3, fifth.FirstQualifyingQuantity(12));
        Assert.Equal(5, fifth.FirstQualifyingQuantity(24));
        Assert.Equal(4, third.FirstQualifyingQuantity(12));
        Assert.Null(fifth.FirstQualifyingQuantity(0));
    }

    [Fact]
    public void Exact_third_boundary_uses_integer_cross_multiplication()
    {
        Discount scheme = CartonScheme(tierValue: 10m, min: "1/3");

        // 1/3 of a 12-carton is exactly 4 pieces; 3 pieces stay below.
        Assert.Equal(0, Evaluate(scheme, Line(quantity: 3, piecesPerCarton: 12)));
        Assert.Equal(4_000, Evaluate(scheme, Line(quantity: 4, unitPrice: 10_000, piecesPerCarton: 12)));
    }

    [Fact]
    public void Card_preview_does_not_apply_the_percent_below_the_carton_threshold()
    {
        var productId = Guid.NewGuid();
        Discount scheme = CartonScheme(tierValue: 10m, min: "1/5");
        DiscountCandidate candidate = Candidate(scheme, new HashSet<Guid> { productId });
        var audience = new DiscountAudience(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []);

        // Reference quantity 1 (first valid order quantity): no applied discount on the
        // card, but the first qualifying quantity (3 pieces) is the suggestion.
        Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
            productId, 10_000, 1, 12, new HashSet<Guid>(), audience, [candidate], At);
        Assert.True(preview.IsSuccess);
        Assert.False(preview.Value.HasDiscount);
        Assert.Equal(0, preview.Value.DiscountAmountMinorUnits);
        Assert.Equal(3, preview.Value.SuggestedQuantity);

        Result<ProductPricePreview> reached = ProductPricePreviewPolicy.Preview(
            productId, 10_000, 3, 12, new HashSet<Guid>(), audience, [candidate], At);
        Assert.True(reached.IsSuccess);
        Assert.True(reached.Value.HasDiscount);
        Assert.Equal(10m, reached.Value.DiscountPercent);
    }

    [Fact]
    public void Preview_above_the_fractional_maximum_suggests_nothing()
    {
        var productId = Guid.NewGuid();
        Discount scheme = CartonScheme(tierValue: 10m, min: "1/5", max: "1/2");
        DiscountCandidate candidate = Candidate(scheme, new HashSet<Guid> { productId });
        var audience = new DiscountAudience(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []);

        // 7 pieces of a 12-carton are past the 1/2-carton cap: no tier, no suggestion.
        Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
            productId, 10_000, 7, 12, new HashSet<Guid>(), audience, [candidate], At);

        Assert.True(preview.IsSuccess);
        Assert.False(preview.Value.HasDiscount);
        Assert.Equal(7, preview.Value.SuggestedQuantity);
    }

    [Fact]
    public void Card_preview_with_unknown_packaging_never_suggests_a_carton_quantity()
    {
        var productId = Guid.NewGuid();
        Discount scheme = CartonScheme(tierValue: 10m, min: "1/5");
        DiscountCandidate candidate = Candidate(scheme, new HashSet<Guid> { productId });
        var audience = new DiscountAudience(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []);

        Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
            productId, 10_000, 1, 0, new HashSet<Guid>(), audience, [candidate], At);

        Assert.True(preview.IsSuccess);
        Assert.False(preview.Value.HasDiscount);
        Assert.Equal(1, preview.Value.SuggestedQuantity);
    }

    [Fact]
    public void Progress_counts_pieces_toward_the_exact_carton_fraction()
    {
        Discount scheme = CartonScheme(tierValue: 10m, min: "1/5");
        DiscountCandidate candidate = Candidate(scheme);

        LadderProgress? below = DiscountProgressPolicy.Calculate(candidate, 2, 12, 0, new HashSet<Guid>());
        Assert.NotNull(below);
        Assert.True(below.ShowProgress);
        Assert.False(below.IsActive);
        Assert.Equal(2, below.CountedQuantity);
        Assert.Equal(3, below.TargetQuantity);
        Assert.Equal(1, below.RemainingQuantity);
        Assert.Equal("از 1/5 جعبه", below.TargetLabel);

        LadderProgress? reached = DiscountProgressPolicy.Calculate(candidate, 3, 12, 0, new HashSet<Guid>());
        Assert.NotNull(reached);
        Assert.True(reached.IsActive);
    }

    [Theory]
    [InlineData("Piece", "1/4", null, 0, 0, false)]
    [InlineData("Box", "1/0", null, 0, 0, false)]
    [InlineData("Box", "1/2", "1/5", 0, 0, false)]
    [InlineData("Box", "1/4", null, 3, 0, false)]
    [InlineData("Box", "0.25", null, 0, 0, true)]
    [InlineData("Box", "۱/۴", "1/2", 0, 0, true)]
    [InlineData("Box", null, null, 0, 0, false)]
    [InlineData("Piece", null, null, 5, 0, true)]
    [InlineData("Carton", "0.25", null, 0, 0, true)]
    public void Admin_tier_rules_match_the_unit_contract(
        string unit,
        string? minFraction,
        string? maxFraction,
        int minQuantity,
        int maxQuantity,
        bool expected)
    {
        var tier = new DiscountTierInput(minQuantity, maxQuantity, 0, 0, 10m, minFraction, maxFraction);
        Assert.Equal(expected, DiscountTierInputRules.IsValid(unit, tier));
    }

    private static Discount CartonScheme(
        decimal tierValue = 10m,
        string? min = null,
        string? max = null,
        PromotionValueKind valueKind = PromotionValueKind.Percent) =>
        CartonScheme([(min, max, tierValue)], valueKind);

    private static Discount CartonScheme(
        IReadOnlyList<(string? Min, string? Max, decimal Value)> tiers,
        PromotionValueKind valueKind = PromotionValueKind.Percent)
    {
        Result<Discount> created = Discount.Create(
            "carton-volume",
            "CARTONVOL",
            DiscountCategory.Volume,
            valueKind,
            50m,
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
        created.Value.ConfigureMethodAndUnit(null, DiscountQuantityUnit.Box);

        var built = new List<DiscountTier>();
        foreach ((string? tierMin, string? tierMax, decimal tierValue) in tiers)
        {
            FractionQuantity? minFraction = null;
            if (tierMin is not null)
            {
                Assert.True(FractionQuantity.TryParse(tierMin, out FractionQuantity parsed));
                minFraction = parsed;
            }

            FractionQuantity? maxFraction = null;
            if (tierMax is not null)
            {
                Assert.True(FractionQuantity.TryParse(tierMax, out FractionQuantity parsed));
                maxFraction = parsed;
            }

            Result<DiscountTier> tier = DiscountTier.CreateCarton(
                created.Value.Id, minFraction, maxFraction, 0, 0, tierValue);
            Assert.True(tier.IsSuccess);
            built.Add(tier.Value);
        }

        Assert.True(created.Value.ReplaceTiers(built).IsSuccess);
        return created.Value;
    }

    private static Discount PieceScheme()
    {
        Result<Discount> created = Discount.Create(
            "piece-volume",
            "PIECEVOL",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            50m,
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
        Result<DiscountTier> tier = DiscountTier.Create(created.Value.Id, 2, 0, 0, 0, 10m);
        Assert.True(tier.IsSuccess);
        Assert.True(created.Value.ReplaceTiers([tier.Value]).IsSuccess);
        return created.Value;
    }

    private static long Evaluate(Discount scheme, DiscountLine line) =>
        EvaluateDetailed(scheme, [line]).DiscountMinorUnits;

    private static long EvaluateMany(
        Discount scheme,
        IReadOnlyList<DiscountLine> lines,
        IReadOnlySet<Guid>? productIds = null) =>
        EvaluateDetailed([Candidate(scheme, productIds)], lines).DiscountMinorUnits;

    private static DiscountEvaluation EvaluateDetailed(Discount scheme, IReadOnlyList<DiscountLine> lines) =>
        EvaluateDetailed([Candidate(scheme)], lines);

    private static DiscountEvaluation EvaluateDetailed(
        IReadOnlyList<DiscountCandidate> candidates,
        IReadOnlyList<DiscountLine> lines)
    {
        var audience = new DiscountAudience(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []);
        Result<DiscountEvaluation> result = DiscountEngine.Evaluate(lines, audience, candidates, At);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static DiscountCandidate Candidate(Discount scheme, IReadOnlySet<Guid>? productIds = null) =>
        new(
            scheme,
            productIds ?? new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            [.. scheme.Tiers]);

    private static DiscountLine Line(
        Guid? productId = null,
        int quantity = 1,
        long unitPrice = 10_000,
        int piecesPerCarton = 12) =>
        new(
            Guid.NewGuid(),
            productId ?? Guid.NewGuid(),
            null,
            quantity,
            unitPrice,
            piecesPerCarton,
            new HashSet<Guid>());
}
