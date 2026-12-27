using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class ProductPricePreviewTests
{
    private static readonly DateTime At = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Preview_suggests_volume_tier_without_applying_it_below_min_quantity()
    {
        var productId = Guid.NewGuid();
        Discount scheme = Volume(productId, headerValue: 50m, minCart: 1_000_000m, minQty: 5, tierValue: 10m);
        DiscountCandidate candidate = Candidate(scheme, new HashSet<Guid> { productId });

        Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
            productId,
            1_000,
            1,
            1,
            new HashSet<Guid>(),
            Audience(),
            [candidate],
            At);

        Assert.True(preview.IsSuccess);
        Assert.False(preview.Value.HasDiscount);
        Assert.Equal(1_000, preview.Value.FinalPriceMinorUnits);
        Assert.Equal(0, preview.Value.DiscountAmountMinorUnits);
        Assert.Equal(0, preview.Value.LineDiscountAmountMinorUnits);
        Assert.Equal(0m, preview.Value.DiscountPercent);
        Assert.Equal(10m, preview.Value.MaxMarginPercent);
        Assert.Equal(1, preview.Value.Quantity);
        Assert.Equal(5, preview.Value.SuggestedQuantity);
    }

    [Fact]
    public void Preview_does_not_apply_next_volume_tier_to_quantity_in_a_tier_gap()
    {
        var productId = Guid.NewGuid();
        Result<Discount> created = Discount.Create(
            "volume-gap",
            "VOL-GAP",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            7m,
            0,
            0,
            100,
            false,
            false,
            1,
            0,
            null,
            null,
            At);
        Assert.True(created.IsSuccess);
        DiscountTier firstTier = VolumeTierFixtures.Percent(created.Value.Id, 1, 3, 7m, 1, VolumeCalculationBasis.Unit, productId);
        DiscountTier secondTier = VolumeTierFixtures.Percent(created.Value.Id, 5, null, 10m, 2, VolumeCalculationBasis.Unit, productId);
        Assert.True(created.Value.ReplaceTiers([firstTier, secondTier]).IsSuccess);

        Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
            productId,
            7_000_000,
            4,
            1,
            new HashSet<Guid>(),
            Audience(),
            [Candidate(created.Value, new HashSet<Guid> { productId })],
            At);

        Assert.True(preview.IsSuccess);
        Assert.False(preview.Value.HasDiscount);
        Assert.Equal(7_000_000, preview.Value.OriginalPriceMinorUnits);
        Assert.Equal(7_000_000, preview.Value.FinalPriceMinorUnits);
        Assert.Equal(0, preview.Value.DiscountAmountMinorUnits);
        Assert.Equal(0, preview.Value.LineDiscountAmountMinorUnits);
        Assert.Equal(0m, preview.Value.DiscountPercent);
        Assert.Equal(10m, preview.Value.MaxMarginPercent);
        Assert.Equal(4, preview.Value.Quantity);
        Assert.Equal(5, preview.Value.SuggestedQuantity);
    }

    [Fact]
    public void Preview_max_margin_is_scheme_ceiling_not_active_volume_tier()
    {
        var productId = Guid.NewGuid();
        Result<Discount> created = Discount.Create(
            "volume-ladder",
            "VOL-LADDER",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            4m,
            0,
            0,
            100,
            false,
            false,
            1,
            0,
            null,
            null,
            At);
        Assert.True(created.IsSuccess);
        DiscountTier low = VolumeTierFixtures.Percent(created.Value.Id, 3, 4, 4m, 1, VolumeCalculationBasis.Unit, productId);
        DiscountTier high = VolumeTierFixtures.Percent(created.Value.Id, 5, null, 8m, 2, VolumeCalculationBasis.Unit, productId);
        Assert.True(created.Value.ReplaceTiers([low, high]).IsSuccess);

        Result<ProductPricePreview> atLowTier = ProductPricePreviewPolicy.Preview(
            productId,
            10_000,
            3,
            1,
            new HashSet<Guid>(),
            Audience(),
            [Candidate(created.Value, new HashSet<Guid> { productId })],
            At);

        Assert.True(atLowTier.IsSuccess);
        Assert.True(atLowTier.Value.HasDiscount);
        Assert.Equal(4m, atLowTier.Value.DiscountPercent);
        Assert.Equal(8m, atLowTier.Value.MaxMarginPercent);

        Result<ProductPricePreview> belowTiers = ProductPricePreviewPolicy.Preview(
            productId,
            10_000,
            1,
            1,
            new HashSet<Guid>(),
            Audience(),
            [Candidate(created.Value, new HashSet<Guid> { productId })],
            At);

        Assert.True(belowTiers.IsSuccess);
        Assert.False(belowTiers.Value.HasDiscount);
        Assert.Equal(0m, belowTiers.Value.DiscountPercent);
        Assert.Equal(8m, belowTiers.Value.MaxMarginPercent);
    }

    [Fact]
    public void Preview_does_not_apply_volume_to_a_product_outside_the_selection()
    {
        var selected = Guid.NewGuid();
        Discount scheme = Volume(selected, headerValue: 50m, minCart: 0, minQty: 1, tierValue: 10m);
        DiscountCandidate candidate = Candidate(scheme, new HashSet<Guid> { selected });

        Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
            Guid.NewGuid(),
            1_000,
            1,
            1,
            new HashSet<Guid>(),
            Audience(),
            [candidate],
            At);

        Assert.True(preview.IsSuccess);
        Assert.False(preview.Value.HasDiscount);
        Assert.Equal(1_000, preview.Value.FinalPriceMinorUnits);
    }

    [Fact]
    public void Preview_does_not_apply_volume_when_the_product_is_absent_from_every_tier()
    {
        var selected = Guid.NewGuid();
        Discount scheme = Volume(selected, headerValue: 50m, minCart: 0, minQty: 1, tierValue: 10m);
        DiscountCandidate candidate = Candidate(scheme, scheme.VolumeProductIds());

        Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
            Guid.NewGuid(),
            1_000,
            1,
            1,
            new HashSet<Guid>(),
            Audience(),
            [candidate],
            At);

        Assert.True(preview.IsSuccess);
        Assert.False(preview.Value.HasDiscount);
        Assert.Equal(1_000, preview.Value.FinalPriceMinorUnits);
    }

    [Fact]
    public void Preview_applies_volume_with_vendor_when_preview_vendor_matches()
    {
        var productId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        Discount scheme = Volume(productId, headerValue: 50m, minCart: 0, minQty: 1, tierValue: 10m);
        DiscountCandidate candidate = Candidate(scheme, new HashSet<Guid> { productId }, new HashSet<Guid> { vendorId });

        Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
            productId,
            1_000,
            1,
            1,
            new HashSet<Guid>(),
            Audience(),
            [candidate],
            At,
            vendorId);

        Assert.True(preview.IsSuccess);
        Assert.True(preview.Value.HasDiscount);
        Assert.Equal(900, preview.Value.FinalPriceMinorUnits);
    }

    [Fact]
    public void Preview_does_not_apply_volume_with_vendor_when_preview_vendor_differs()
    {
        var productId = Guid.NewGuid();
        Discount scheme = Volume(productId, headerValue: 50m, minCart: 0, minQty: 1, tierValue: 10m);
        DiscountCandidate candidate = Candidate(
            scheme,
            new HashSet<Guid> { productId },
            new HashSet<Guid> { Guid.NewGuid() });

        Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
            productId,
            1_000,
            1,
            1,
            new HashSet<Guid>(),
            Audience(),
            [candidate],
            At,
            Guid.NewGuid());

        Assert.True(preview.IsSuccess);
        Assert.False(preview.Value.HasDiscount);
        Assert.Equal(1_000, preview.Value.FinalPriceMinorUnits);
    }

    [Fact]
    public void Preview_does_not_apply_volume_with_vendor_when_preview_has_no_vendor()
    {
        var productId = Guid.NewGuid();
        Discount scheme = Volume(productId, headerValue: 50m, minCart: 0, minQty: 1, tierValue: 10m);
        DiscountCandidate candidate = Candidate(
            scheme,
            new HashSet<Guid> { productId },
            new HashSet<Guid> { Guid.NewGuid() });

        Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
            productId,
            1_000,
            1,
            1,
            new HashSet<Guid>(),
            Audience(),
            [candidate],
            At);

        Assert.True(preview.IsSuccess);
        Assert.False(preview.Value.HasDiscount);
        Assert.Equal(1_000, preview.Value.FinalPriceMinorUnits);
    }

    [Fact]
    public void Preview_applies_product_discount_without_products_to_any_catalog_item()
    {
        Result<Discount> created = Discount.Create(
            "sku",
            "SKU",
            DiscountCategory.Product,
            PromotionValueKind.Percent,
            10m,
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
        DiscountCandidate candidate = Candidate(created.Value, new HashSet<Guid>());

        Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
            Guid.NewGuid(),
            1_000,
            1,
            1,
            new HashSet<Guid>(),
            Audience(),
            [candidate],
            At);

        Assert.True(preview.IsSuccess);
        Assert.True(preview.Value.HasDiscount);
        Assert.Equal(900, preview.Value.FinalPriceMinorUnits);
    }

    [Fact]
    public void Preview_suggests_exact_quantity_for_single_product_combo()
    {
        var productId = Guid.NewGuid();
        Result<Discount> created = Discount.Create(
            "combo",
            "COMBO",
            DiscountCategory.Combo,
            PromotionValueKind.Percent,
            1m,
            0,
            0,
            0,
            true,
            false,
            1,
            0,
            null,
            null,
            At);
        Assert.True(created.IsSuccess);
        DiscountCandidate candidate = Candidate(
            created.Value,
            new HashSet<Guid> { productId },
            productQuantities: new Dictionary<Guid, int> { [productId] = 3 });

        Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
            productId,
            1_000,
            1,
            1,
            new HashSet<Guid>(),
            Audience(),
            [candidate],
            At);

        Assert.True(preview.IsSuccess);
        Assert.False(preview.Value.HasDiscount);
        Assert.Equal(1_000, preview.Value.FinalPriceMinorUnits);
        Assert.Equal(0, preview.Value.DiscountAmountMinorUnits);
        Assert.Equal(1m, preview.Value.MaxMarginPercent);
        Assert.Equal(3, preview.Value.SuggestedQuantity);
    }

    [Fact]
    public void Preview_exposes_exact_target_for_a_product_in_multi_product_combo()
    {
        var productId = Guid.NewGuid();
        var companionProductId = Guid.NewGuid();
        Result<Discount> created = Discount.Create(
            "multi combo",
            "MULTI-COMBO",
            DiscountCategory.Combo,
            PromotionValueKind.Percent,
            5m,
            0,
            0,
            0,
            true,
            false,
            1,
            0,
            null,
            null,
            At);
        Assert.True(created.IsSuccess);
        DiscountCandidate candidate = Candidate(
            created.Value,
            new HashSet<Guid> { productId, companionProductId },
            productQuantities: new Dictionary<Guid, int>
            {
                [productId] = 3,
                [companionProductId] = 2
            });

        Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
            productId,
            1_000,
            1,
            1,
            new HashSet<Guid>(),
            Audience(),
            [candidate],
            At);

        Assert.True(preview.IsSuccess);
        Assert.False(preview.Value.HasDiscount);
        Assert.Equal(3, preview.Value.SuggestedQuantity);
        Assert.Equal(5m, preview.Value.MaxMarginPercent);
    }

    private static DiscountAudience Audience() =>
        new(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []);

    private static DiscountCandidate Candidate(
        Discount scheme,
        IReadOnlySet<Guid> productIds,
        IReadOnlySet<Guid>? vendorIds = null,
        IReadOnlyDictionary<Guid, int>? productQuantities = null) =>
        new(
            scheme,
            productIds,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            vendorIds ?? new HashSet<Guid>(),
            [.. scheme.Tiers],
            productQuantities);

    private static Discount Volume(Guid productId, decimal headerValue, decimal minCart, int minQty, decimal tierValue)
    {
        Result<Discount> created = Discount.Create(
            "volume",
            "VOL",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            headerValue,
            minCart,
            0,
            100,
            false,
            false,
            1,
            0,
            null,
            null,
            At);
        Assert.True(created.IsSuccess);
        DiscountTier tier = VolumeTierFixtures.Reward(
            created.Value.Id,
            minQty,
            null,
            tierValue,
            1,
            VolumeCalculationBasis.Unit,
            productId);
        Assert.True(created.Value.ReplaceTiers([tier]).IsSuccess);
        return created.Value;
    }
}
