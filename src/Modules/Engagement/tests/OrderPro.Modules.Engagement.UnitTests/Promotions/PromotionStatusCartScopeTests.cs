using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Engagement.UnitTests.Promotions;

public sealed class PromotionStatusCartScopeTests
{
    [Fact]
    public void Vendor_and_product_scope_exclude_unrelated_cart_lines()
    {
        var vendor = Guid.NewGuid();
        var product = Guid.NewGuid();
        DiscountCandidate candidate = Candidate([product], [vendor]);
        PromotionCartLine included = Line(product, vendor, 2, 1_391_130);
        PromotionCartLine otherVendor = Line(product, Guid.NewGuid(), 3, 5_000_000);
        PromotionCartLine otherProduct = Line(Guid.NewGuid(), vendor, 4, 7_000_000);

        PromotionCartLine[] vendorLines = PromotionStatusCartScope.VendorLines(
            candidate, [included, otherVendor, otherProduct]);
        PromotionCartLine[] eligible = PromotionStatusCartScope.EligibleLines(candidate, vendorLines);

        Assert.Equal(2, vendorLines.Length);
        Assert.Same(included, Assert.Single(eligible));
        Assert.Equal(2_782_260, PromotionStatusCartScope.Subtotal(eligible));
    }

    [Fact]
    public void Same_product_with_different_line_prices_keeps_both_amounts()
    {
        var vendor = Guid.NewGuid();
        var product = Guid.NewGuid();
        DiscountCandidate candidate = Candidate([product], [vendor]);
        PromotionCartLine first = Line(product, vendor, 1, 1_391_130);
        PromotionCartLine second = Line(product, vendor, 2, 2_707_500);

        PromotionCartLine[] eligible = PromotionStatusCartScope.EligibleLines(
            candidate, PromotionStatusCartScope.VendorLines(candidate, [first, second]));

        Assert.Equal(2, eligible.Length);
        Assert.Equal(6_806_130, PromotionStatusCartScope.Subtotal(eligible));
        Assert.NotEqual(first.ItemId, second.ItemId);
    }

    [Fact]
    public void Volume_progress_does_not_combine_quantities_across_branches()
    {
        var product = Guid.NewGuid();
        var vendor = Guid.NewGuid();
        DiscountCandidate candidate = Candidate([product], [vendor]);
        candidate.Scheme.ConfigureMethodAndUnit(null, DiscountQuantityUnit.Carton);
        PromotionCartLine first = Line(product, vendor, 6, 1_000_000);
        PromotionCartLine second = Line(product, vendor, 6, 2_000_000);

        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> progress =
            GetMobilePromotionStatusQueryHandler.BuildProgress(
                candidate,
                [first, second],
                [first, second],
                new Dictionary<Guid, CatalogProductDiscountFacts>(),
                18_000_000,
                new HashSet<Guid> { product });

        Assert.Equal(2, progress.Count);
        Assert.All(progress, item =>
        {
            Assert.False(item.Progress?.IsActive);
            Assert.Equal(6, item.Progress?.CountedQuantity);
        });
    }

    [Fact]
    public void Combo_progress_requires_the_exact_quantity_of_each_product()
    {
        var product = Guid.NewGuid();
        var vendor = Guid.NewGuid();
        Result<Discount> created = Discount.Create(
            "combo", "COMBO", DiscountCategory.Combo, PromotionValueKind.Percent,
            15m, 0, 0, 0, false, false, 1, 0, null, null,
            new DateTime(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc));
        Assert.True(created.IsSuccess);
        var candidate = new DiscountCandidate(
            created.Value, new HashSet<Guid> { product }, new HashSet<Guid>(),
            new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(),
            new HashSet<Guid> { vendor }, [], new Dictionary<Guid, int> { [product] = 3 });
        PromotionCartLine line = Line(product, vendor, 1, 1_000_000);

        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> below =
            GetMobilePromotionStatusQueryHandler.BuildProgress(
                candidate, [line], [line], [], 1_000_000, new HashSet<Guid> { product });
        Assert.False(Assert.Single(below).Progress?.IsActive);
        Assert.Equal(2, below[0].Progress?.RemainingQuantity);

        PromotionCartLine exact = line with { Quantity = 3 };
        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> met =
            GetMobilePromotionStatusQueryHandler.BuildProgress(
                candidate, [exact], [exact], [], 3_000_000, new HashSet<Guid> { product });
        Assert.True(Assert.Single(met).Progress?.IsActive);

        PromotionCartLine excess = line with { Quantity = 4 };
        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> over =
            GetMobilePromotionStatusQueryHandler.BuildProgress(
                candidate, [excess], [excess], [], 4_000_000, new HashSet<Guid> { product });
        Assert.False(Assert.Single(over).Progress?.IsActive);
    }

    [Fact]
    public void Empty_cart_does_not_claim_a_zero_minimum_volume_discount()
    {
        var product = Guid.NewGuid();
        Result<Discount> created = Discount.Create(
            "volume", "VOL0", DiscountCategory.Volume, PromotionValueKind.Percent,
            4m, 0, 0, 0, false, false, 1, 0, null, null,
            new DateTime(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc));
        Assert.True(created.IsSuccess);
        var candidate = new DiscountCandidate(
            created.Value, new HashSet<Guid> { product }, new HashSet<Guid>(),
            new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(),
            new HashSet<Guid>(), [], null);

        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> progress =
            GetMobilePromotionStatusQueryHandler.BuildProgress(
                candidate, [], [], [], 0, new HashSet<Guid>());

        Assert.False(Assert.Single(progress).Progress?.IsActive);
        Assert.Equal(1, progress[0].Progress?.RemainingQuantity);
    }

    [Fact]
    public void Product_scheme_without_an_eligible_line_is_incomplete()
    {
        var product = Guid.NewGuid();
        Result<Discount> created = Discount.Create(
            "product", "PRODUCT", DiscountCategory.Product, PromotionValueKind.Percent,
            4m, 0, 0, 0, false, false, 1, 0, null, null,
            new DateTime(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc));
        Assert.True(created.IsSuccess);
        var candidate = new DiscountCandidate(
            created.Value, new HashSet<Guid> { product }, new HashSet<Guid>(),
            new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(),
            new HashSet<Guid>(), [], null);
        PromotionCartLine unrelated = Line(Guid.NewGuid(), Guid.NewGuid(), 1, 1_000_000);

        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> progress =
            GetMobilePromotionStatusQueryHandler.BuildProgress(
                candidate, [unrelated], [], [], 1_000_000,
                new HashSet<Guid> { unrelated.ProductId });

        Assert.False(Assert.Single(progress).Progress?.IsActive);
    }

    private static DiscountCandidate Candidate(
        Guid[] productIds,
        Guid[] vendorIds)
    {
        Result<Discount> created = Discount.Create(
            "volume", "VOL", DiscountCategory.Volume, PromotionValueKind.Percent,
            4m, 0, 0, 1, false, false, 1, 0, null, null,
            new DateTime(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc));
        Assert.True(created.IsSuccess);
        return new DiscountCandidate(
            created.Value, productIds.ToHashSet(), new HashSet<Guid>(),
            new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(),
            vendorIds.ToHashSet(), Array.Empty<DiscountTier>());
    }

    private static PromotionCartLine Line(
        Guid productId, Guid vendorId, int quantity, long unitPrice) =>
        new(Guid.NewGuid(), productId, vendorId, Guid.NewGuid(), quantity,
            unitPrice, 12, 12, []);
}
