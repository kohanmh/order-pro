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
        DiscountTier cartonTier = OrderPro.Modules.Engagement.UnitTests.Discounts.VolumeTierFixtures.Percent(
            candidate.Scheme.Id, 1m, null, 4m, 1, VolumeCalculationBasis.Carton, product);
        candidate = candidate with { Tiers = [cartonTier] };
        PromotionCartLine first = Line(product, vendor, 6, 1_000_000);
        PromotionCartLine second = Line(product, vendor, 6, 2_000_000);

        foreach (PromotionCartLine branchLine in new[] { first, second })
        {
            List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> progress =
                GetMobilePromotionStatusQueryHandler.BuildProgress(
                    candidate,
                    [branchLine],
                    [branchLine],
                    new Dictionary<Guid, CatalogProductDiscountFacts>(),
                    18_000_000,
                    new HashSet<Guid> { product });

            Assert.Single(progress);
            Assert.False(progress[0].Progress?.IsActive);
            Assert.Equal(500, progress[0].Progress?.CountedQuantity);
        }
    }

    [Fact]
    public void Piece_volume_progress_sums_eligible_products_within_one_branch()
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        DiscountCandidate baseCandidate = Candidate([firstId, secondId], [vendorId]);
        DiscountTier tier = OrderPro.Modules.Engagement.UnitTests.Discounts.VolumeTierFixtures.Percent(
            baseCandidate.Scheme.Id, 10, null, 4m, 1, VolumeCalculationBasis.Unit, firstId, secondId);
        DiscountCandidate candidate = baseCandidate with { Tiers = [tier] };
        PromotionCartLine first = Line(firstId, vendorId, 6, 1_000);
        PromotionCartLine second = Line(secondId, vendorId, 4, 1_000) with { VendorBranchId = first.VendorBranchId };
        PromotionCartLine unrelated = Line(Guid.NewGuid(), vendorId, 4, 1_000) with { VendorBranchId = first.VendorBranchId };

        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> complete =
            GetMobilePromotionStatusQueryHandler.BuildProgress(candidate,
                [first, second, unrelated], [first, second], [], 14_000, new HashSet<Guid>());
        Assert.Equal(10, Assert.Single(complete).Progress?.CountedQuantity);
        Assert.True(complete[0].Progress?.IsActive);

        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> incomplete =
            GetMobilePromotionStatusQueryHandler.BuildProgress(candidate,
                [first, second, unrelated], [first], [], 14_000, new HashSet<Guid>());
        Assert.Equal(6, Assert.Single(incomplete).Progress?.CountedQuantity);
        Assert.Equal(4, incomplete[0].Progress?.RemainingQuantity);
    }

    [Fact]
    public void Carton_progress_keeps_each_branch_and_preserves_its_packaging()
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        DiscountCandidate candidate = Candidate([firstId, secondId], [vendorId]);
        DiscountTier tier = OrderPro.Modules.Engagement.UnitTests.Discounts.VolumeTierFixtures.Percent(
            candidate.Scheme.Id, 1m, null, 4m, 1, VolumeCalculationBasis.Carton, firstId, secondId);
        candidate = candidate with { Tiers = [tier] };
        PromotionCartLine first = Line(firstId, vendorId, 6, 1_000);
        PromotionCartLine second = Line(secondId, vendorId, 18, 1_000) with { PiecesPerCarton = 24 };

        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> firstProgress =
            GetMobilePromotionStatusQueryHandler.BuildProgress(candidate,
                [first], [first], [], 6_000, new HashSet<Guid>());
        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> secondProgress =
            GetMobilePromotionStatusQueryHandler.BuildProgress(candidate,
                [second], [second], [], 18_000, new HashSet<Guid>());

        Assert.Equal(50, Assert.Single(firstProgress).Progress?.ProgressPercent);
        Assert.Equal(75, Assert.Single(secondProgress).Progress?.ProgressPercent);
    }

    [Fact]
    public void Piece_volume_tier_activates_on_quantity_only_amount_bound_is_ignored()
    {
        var productId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        DiscountCandidate baseCandidate = Candidate([productId], [vendorId]);
        // Compatibility Create still accepts minAmount, but piece/carton tiers ignore it.
        DiscountTier tier = OrderPro.Modules.Engagement.UnitTests.Discounts.VolumeTierFixtures.Percent(
            baseCandidate.Scheme.Id, 10, null, 4m, 1, VolumeCalculationBasis.Unit, productId);
        DiscountCandidate candidate = baseCandidate with { Tiers = [tier] };
        PromotionCartLine shortQty = Line(productId, vendorId, 9, 1_000);

        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> below =
            GetMobilePromotionStatusQueryHandler.BuildProgress(candidate,
                [shortQty], [shortQty], [], 9_000, new HashSet<Guid>());

        Assert.Single(below);
        Assert.Equal(9, below[0].Progress?.CountedQuantity);
        Assert.False(below[0].Progress?.IsActive);
        Assert.False(MobilePromotionStatusPolicy.IsPurchaseConditionMet(candidate.Scheme,
            [.. below.Select(item => (item.ProductId, item.Progress))]));

        // Qty meets ThresholdFrom even when line amount is below the discarded minAmount.
        PromotionCartLine enoughQty = Line(productId, vendorId, 10, 500);
        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> met =
            GetMobilePromotionStatusQueryHandler.BuildProgress(candidate,
                [enoughQty], [enoughQty], [], 5_000, new HashSet<Guid>());
        Assert.Single(met);
        Assert.Equal(10, met[0].Progress?.CountedQuantity);
        Assert.True(met[0].Progress?.IsActive);
        Assert.True(MobilePromotionStatusPolicy.IsPurchaseConditionMet(candidate.Scheme,
            [.. met.Select(item => (item.ProductId, item.Progress))]));
    }

    [Fact]
    public void Piece_volume_progress_does_not_combine_independent_branches()
    {
        var productId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        DiscountCandidate baseCandidate = Candidate([productId], [vendorId]);
        DiscountTier tier = OrderPro.Modules.Engagement.UnitTests.Discounts.VolumeTierFixtures.Percent(
            baseCandidate.Scheme.Id, 10, null, 4m, 1, VolumeCalculationBasis.Unit, productId);
        DiscountCandidate candidate = baseCandidate with { Tiers = [tier] };
        PromotionCartLine first = Line(productId, vendorId, 6, 1_000);
        PromotionCartLine second = Line(productId, vendorId, 4, 1_000);

        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> progress =
            GetMobilePromotionStatusQueryHandler.BuildProgress(candidate,
                [first, second], [first, second], [], 10_000, new HashSet<Guid>());

        Assert.Equal(10, Assert.Single(progress).Progress?.CountedQuantity);
        Assert.True(progress[0].Progress?.IsActive);
        Assert.True(MobilePromotionStatusPolicy.IsPurchaseConditionMet(candidate.Scheme,
            [.. progress.Select(item => (item.ProductId, item.Progress))]));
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
    public void Combo_progress_waits_for_all_required_products_even_when_distinct_minimum_is_one()
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        Result<Discount> created = Discount.Create(
            "combo", "COMBO-REQUIRED", DiscountCategory.Combo, PromotionValueKind.Percent,
            1m, 0, 0, 0, false, false, 1, 0, null, null,
            new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc));
        Assert.True(created.IsSuccess);
        var rules = new ComboDiscountRules(1, null, ComboRewardScope.QualifiedProducts,
        [
            new ComboProductCondition(firstId, true, ComboQuantityComparison.AnyPositive, null),
            new ComboProductCondition(secondId, true, ComboQuantityComparison.Exact, 1)
        ]);
        var candidate = new DiscountCandidate(created.Value,
            new HashSet<Guid> { firstId, secondId }, new HashSet<Guid>(),
            new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(),
            new HashSet<Guid> { vendorId }, []);
        PromotionCartLine first = Line(firstId, vendorId, 1, 1_000);
        PromotionCartLine second = Line(secondId, vendorId, 1, 1_000) with
        {
            VendorBranchId = first.VendorBranchId
        };

        ComboQualification partial = rules.Evaluate([(firstId, 1)]);
        LadderProgress partialProgress = Assert.IsType<LadderProgress>(Assert.Single(
            GetMobilePromotionStatusQueryHandler.BuildProgress(candidate, [first], [first], [],
                1_000, new HashSet<Guid> { firstId }, partial)).Progress);
        Assert.Equal(1, partial.QualifiedCount);
        Assert.False(partialProgress.IsActive);
        Assert.InRange(partialProgress.ProgressPercent, 1, 99);

        ComboQualification complete = rules.Evaluate([(firstId, 1), (secondId, 1)]);
        LadderProgress completeProgress = Assert.IsType<LadderProgress>(Assert.Single(
            GetMobilePromotionStatusQueryHandler.BuildProgress(candidate, [first, second],
                [first, second], [], 2_000, new HashSet<Guid> { firstId, secondId }, complete)).Progress);
        Assert.True(completeProgress.IsActive);
        Assert.Equal(100, completeProgress.ProgressPercent);

        ComboQualification excess = rules.Evaluate([(firstId, 1), (secondId, 2)]);
        LadderProgress excessProgress = Assert.IsType<LadderProgress>(Assert.Single(
            GetMobilePromotionStatusQueryHandler.BuildProgress(candidate, [first, second with { Quantity = 2 }],
                [first, second with { Quantity = 2 }], [], 3_000,
                new HashSet<Guid> { firstId, secondId }, excess)).Progress);
        Assert.False(excessProgress.IsActive);
        Assert.True(excessProgress.ProgressPercent < 100);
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
        DiscountTier tier = OrderPro.Modules.Engagement.UnitTests.Discounts.VolumeTierFixtures.Percent(
            created.Value.Id, 1, null, 4m, 1, VolumeCalculationBasis.Unit, product);
        Assert.True(created.Value.ReplaceTiers([tier]).IsSuccess);
        var candidate = new DiscountCandidate(
            created.Value, new HashSet<Guid> { product }, new HashSet<Guid>(),
            new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(),
            new HashSet<Guid>(), [tier], null);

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


    [Theory]
    [InlineData(3299, false, 99)]
    [InlineData(3300, true, 100)]
    public void Status_uses_exact_qualification_even_when_display_reaches_target(
        int quantity, bool isActive, int progressPercent)
    {
        var product = Guid.NewGuid();
        var vendor = Guid.NewGuid();
        DiscountCandidate candidate = Candidate([product], [vendor]);
        candidate.Scheme.ConfigureMethodAndUnit(null, DiscountQuantityUnit.Carton);
        DiscountTier tier = OrderPro.Modules.Engagement.UnitTests.Discounts.VolumeTierFixtures.Percent(
            candidate.Scheme.Id, 0.33m, null, 4m, 1, VolumeCalculationBasis.Carton, product);
        candidate = candidate with { Tiers = [tier] };
        PromotionCartLine line = Line(product, vendor, quantity, 1000) with { PiecesPerCarton = 10000 };

        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> items =
            GetMobilePromotionStatusQueryHandler.BuildProgress(candidate,
            [line], [line], [], quantity * 1000L, new HashSet<Guid> { product });

        LadderProgress progress = Assert.IsType<LadderProgress>(Assert.Single(items).Progress);
        Assert.Equal(330, progress.CountedQuantity);
        Assert.Equal(progressPercent, progress.ProgressPercent);
        Assert.Equal(isActive, progress.IsActive);
        if (!isActive)
        {
            Assert.Equal(330, progress.TargetQuantity);
            Assert.Equal(1, progress.RemainingQuantity);
        }

        Assert.Equal(isActive, MobilePromotionStatusPolicy.IsPurchaseConditionMet(
            candidate.Scheme, [.. items.Select(item => (item.ProductId, item.Progress))]));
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
        DiscountTier tier = OrderPro.Modules.Engagement.UnitTests.Discounts.VolumeTierFixtures.Percent(
            created.Value.Id, 1m, null, 4m, 1, VolumeCalculationBasis.Unit, productIds);
        Assert.True(created.Value.ReplaceTiers([tier]).IsSuccess);
        return OrderPro.Modules.Engagement.UnitTests.Discounts.VolumeTierFixtures.Candidate(created.Value) with
        {
            VendorIds = vendorIds.ToHashSet()
        };
    }

    private static PromotionCartLine Line(
        Guid productId, Guid vendorId, int quantity, long unitPrice) =>
        new(Guid.NewGuid(), productId, vendorId, Guid.NewGuid(), quantity,
            unitPrice, 12, 12, []);
}
