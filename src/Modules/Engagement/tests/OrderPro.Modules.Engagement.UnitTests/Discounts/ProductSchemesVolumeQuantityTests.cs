using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class ProductSchemesVolumeQuantityTests
{
    private static readonly DateTime At = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Piece_volume_sums_eligible_cart_lines_and_prefers_focus_quantity()
    {
        var focus = Guid.NewGuid();
        var sibling = Guid.NewGuid();
        var outsider = Guid.NewGuid();
        DiscountCandidate candidate = Candidate(
            Scheme(DiscountQuantityUnit.Piece),
            productIds: [focus, sibling]);

        int counted = DiscountProgressPolicy.ProductSchemesVolumeQuantity(
            candidate,
            focus,
            new HashSet<Guid>(),
            focusQuantity: 4,
            cartProductIds: [focus, sibling, outsider],
            cartProductQuantities: [2, 20, 50]);

        Assert.Equal(24, counted);
    }

    [Fact]
    public void Piece_volume_counts_siblings_even_when_scheme_has_category_ids()
    {
        var focus = Guid.NewGuid();
        var sibling = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        DiscountCandidate candidate = Candidate(
            Scheme(DiscountQuantityUnit.Piece),
            productIds: [focus, sibling],
            categoryIds: [categoryId]);

        // Sibling has no category facts on product-schemes — must still count.
        int counted = DiscountProgressPolicy.ProductSchemesVolumeQuantity(
            candidate,
            focus,
            focusCategoryIds: new HashSet<Guid> { categoryId },
            focusQuantity: 1,
            cartProductIds: [focus, sibling],
            cartProductQuantities: [1, 9]);

        Assert.Equal(10, counted);
    }

    [Fact]
    public void Piece_volume_without_quantities_keeps_focus_only()
    {
        var focus = Guid.NewGuid();
        DiscountCandidate candidate = Candidate(
            Scheme(DiscountQuantityUnit.Piece),
            productIds: [focus]);

        int counted = DiscountProgressPolicy.ProductSchemesVolumeQuantity(
            candidate,
            focus,
            new HashSet<Guid>(),
            focusQuantity: 4,
            cartProductIds: [focus, Guid.NewGuid()],
            cartProductQuantities: []);

        Assert.Equal(4, counted);
    }

    [Fact]
    public void Carton_volume_quantity_helper_stays_focus_product_only()
    {
        var focus = Guid.NewGuid();
        var sibling = Guid.NewGuid();
        DiscountCandidate candidate = Candidate(
            Scheme(DiscountQuantityUnit.Carton),
            productIds: [focus, sibling]);

        int counted = DiscountProgressPolicy.ProductSchemesVolumeQuantity(
            candidate,
            focus,
            new HashSet<Guid>(),
            focusQuantity: 4,
            cartProductIds: [focus, sibling],
            cartProductQuantities: [4, 20]);

        Assert.Equal(4, counted);
    }

    [Fact]
    public void Carton_aggregate_progress_unlocks_higher_tier_from_sibling_lines()
    {
        var focus = Guid.NewGuid();
        var sibling = Guid.NewGuid();
        Discount scheme = Scheme(DiscountQuantityUnit.Carton);
        Result<DiscountTier> tier = DiscountTier.Create(scheme.Id, 1m, null, 0, 0, 7m);
        Assert.True(tier.IsSuccess);
        Assert.True(scheme.ReplaceTiers([tier.Value]).IsSuccess);
        DiscountCandidate candidate = Candidate(scheme, productIds: [focus, sibling]);

        // Focus 1×10 + sibling 9×10 = 1.0 carton → 7% active.
        LadderProgress? progress = DiscountProgressPolicy.ProductSchemesCartonProgress(
            candidate,
            focus,
            new HashSet<Guid>(),
            focusQuantity: 1,
            focusPiecesPerCarton: 10,
            cartProductIds: [focus, sibling],
            cartProductQuantities: [1, 9],
            cartProductPiecesPerCarton: [10, 10],
            cartSubtotalMinorUnits: 0);

        Assert.NotNull(progress);
        Assert.True(progress.IsActive);
        Assert.Equal(100, progress.ProgressPercent);
        Assert.Equal("7٪", progress.ActiveLabel);
        Assert.Equal(0, progress.RemainingQuantity);
    }

    [Fact]
    public void Aggregated_piece_count_unlocks_the_higher_tier_label()
    {
        var focus = Guid.NewGuid();
        var sibling = Guid.NewGuid();
        Discount scheme = Scheme(DiscountQuantityUnit.Piece);
        Result<DiscountTier> low = DiscountTier.Create(scheme.Id, 1m, 23m, 0, 0, 4m);
        Result<DiscountTier> high = DiscountTier.Create(scheme.Id, 24m, null, 0, 0, 8m);
        Assert.True(low.IsSuccess);
        Assert.True(high.IsSuccess);
        Assert.True(scheme.ReplaceTiers([low.Value, high.Value]).IsSuccess);
        DiscountCandidate candidate = Candidate(scheme, productIds: [focus, sibling]);

        int counted = DiscountProgressPolicy.ProductSchemesVolumeQuantity(
            candidate,
            focus,
            new HashSet<Guid>(),
            focusQuantity: 4,
            cartProductIds: [focus, sibling],
            cartProductQuantities: [4, 20]);
        LadderProgress? progress = DiscountProgressPolicy.Calculate(
            candidate,
            counted,
            piecesPerCarton: 0,
            cartSubtotalMinorUnits: 0,
            cartProductIds: new HashSet<Guid> { focus, sibling });

        Assert.Equal(24, counted);
        Assert.NotNull(progress);
        Assert.True(progress.IsActive);
        Assert.Equal("8٪", progress.ActiveLabel);
        Assert.Equal(0, progress.RemainingQuantity);
    }

    private static Discount Scheme(DiscountQuantityUnit unit)
    {
        Result<Discount> created = Discount.Create(
            "vol",
            "VOL",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            8m,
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
        created.Value.ConfigureMethodAndUnit(null, unit);
        return created.Value;
    }

    private static DiscountCandidate Candidate(
        Discount scheme,
        HashSet<Guid>? productIds = null,
        HashSet<Guid>? categoryIds = null) =>
        new(
            scheme,
            productIds ?? new HashSet<Guid>(),
            categoryIds ?? new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            [.. scheme.Tiers]);
}
