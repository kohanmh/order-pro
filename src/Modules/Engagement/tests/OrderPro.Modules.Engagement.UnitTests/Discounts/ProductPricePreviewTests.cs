using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class ProductPricePreviewTests
{
    private static readonly DateTime At = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Preview_applies_volume_tier_for_the_selected_product_below_min_quantity()
    {
        var productId = Guid.NewGuid();
        Discount scheme = Volume(headerValue: 50m, minCart: 1_000_000m, minQty: 5, tierValue: 10m);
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
        Assert.True(preview.Value.HasDiscount);
        Assert.Equal(900, preview.Value.FinalPriceMinorUnits);
        Assert.Equal(1, preview.Value.Quantity);
        Assert.Equal(5, preview.Value.SuggestedQuantity);
    }

    [Fact]
    public void Preview_does_not_apply_volume_to_a_product_outside_the_selection()
    {
        Discount scheme = Volume(headerValue: 50m, minCart: 0, minQty: 1, tierValue: 10m);
        DiscountCandidate candidate = Candidate(scheme, new HashSet<Guid> { Guid.NewGuid() });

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
    public void Preview_applies_volume_without_products_to_any_catalog_item()
    {
        Discount scheme = Volume(headerValue: 50m, minCart: 0, minQty: 1, tierValue: 10m);
        DiscountCandidate candidate = Candidate(scheme, new HashSet<Guid>());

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
    public void Preview_applies_volume_with_vendor_when_preview_vendor_matches()
    {
        var productId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        Discount scheme = Volume(headerValue: 50m, minCart: 0, minQty: 1, tierValue: 10m);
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
        Discount scheme = Volume(headerValue: 50m, minCart: 0, minQty: 1, tierValue: 10m);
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
        Discount scheme = Volume(headerValue: 50m, minCart: 0, minQty: 1, tierValue: 10m);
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

    private static DiscountAudience Audience() =>
        new(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []);

    private static DiscountCandidate Candidate(
        Discount scheme,
        IReadOnlySet<Guid> productIds,
        IReadOnlySet<Guid>? vendorIds = null) =>
        new(
            scheme,
            productIds,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            vendorIds ?? new HashSet<Guid>(),
            [.. scheme.Tiers]);

    private static Discount Volume(decimal headerValue, decimal minCart, int minQty, decimal tierValue)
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
        Result<DiscountTier> tier = DiscountTier.Create(created.Value.Id, minQty, 0, 0, 0, tierValue);
        Assert.True(tier.IsSuccess);
        Assert.True(created.Value.ReplaceTiers([tier.Value]).IsSuccess);
        return created.Value;
    }
}
