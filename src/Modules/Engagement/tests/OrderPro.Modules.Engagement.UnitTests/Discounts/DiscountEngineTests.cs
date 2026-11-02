using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountEngineTests
{
    private static readonly DateTime At = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Empty_targeting_applies_without_a_coupon()
    {
        Discount scheme = Scheme("auto", DiscountCategory.Cart, 10m, requiresCode: false);
        DiscountEvaluation evaluation = Evaluate(scheme, Audience());

        Assert.Equal(1_000, evaluation.DiscountMinorUnits);
        Assert.Single(evaluation.Applied);
    }

    [Fact]
    public void Coupon_discount_is_skipped_until_the_code_is_supplied()
    {
        Discount scheme = Scheme("off10", DiscountCategory.Cart, 10m, requiresCode: true);

        DiscountEvaluation withoutCode = Evaluate(scheme, Audience());
        DiscountEvaluation withCode = Evaluate(scheme, Audience(coupons: ["off10"]));

        Assert.Equal(0, withoutCode.DiscountMinorUnits);
        Assert.Equal(1_000, withCode.DiscountMinorUnits);
    }

    [Fact]
    public void Highest_priority_exclusive_discount_does_not_stack()
    {
        Discount exclusive = Scheme("ex", DiscountCategory.Cart, 10m, exclusive: true, priority: 20);
        Discount stacked = Scheme("stack", DiscountCategory.Cart, 50m, priority: 5);
        DiscountEvaluation evaluation = EvaluateMany([Candidate(exclusive), Candidate(stacked)], Audience());

        AppliedDiscount applied = Assert.Single(evaluation.Applied);
        Assert.Equal(exclusive.Id, applied.DiscountId);
        Assert.Equal(1_000, evaluation.DiscountMinorUnits);
    }

    [Fact]
    public void Payment_discount_requires_the_selected_payment_method()
    {
        var methodId = Guid.NewGuid();
        Discount scheme = Scheme("pay", DiscountCategory.Payment, 10m);
        scheme.ConfigureMethodAndUnit(methodId, DiscountQuantityUnit.Piece);

        DiscountEvaluation mismatch = Evaluate(scheme, Audience(paymentMethodId: Guid.NewGuid()));
        DiscountEvaluation match = Evaluate(scheme, Audience(paymentMethodId: methodId));

        Assert.Equal(0, mismatch.DiscountMinorUnits);
        Assert.Equal(1_000, match.DiscountMinorUnits);
    }

    [Fact]
    public void Closed_window_is_skipped_and_an_open_window_applies()
    {
        Discount expired = Scheme("old", DiscountCategory.Cart, 10m, end: At.AddMinutes(-1));
        Discount future = Scheme("later", DiscountCategory.Cart, 10m, start: At.AddMinutes(1));
        Discount open = Scheme("open", DiscountCategory.Cart, 10m);

        Assert.Equal(0, Evaluate(expired, Audience()).DiscountMinorUnits);
        Assert.Equal(0, Evaluate(future, Audience()).DiscountMinorUnits);
        Assert.Equal(1_000, Evaluate(open, Audience()).DiscountMinorUnits);
    }

    [Fact]
    public void Box_quantity_uses_floor_division()
    {
        Discount scheme = Scheme(
            "vol",
            DiscountCategory.Volume,
            10m,
            minQuantity: 1,
            unit: DiscountQuantityUnit.Box);
        DiscountLine shortOfBox = Line(quantity: 10, piecesPerCarton: 12);
        DiscountLine twoBoxes = Line(quantity: 24, unitPrice: 1_000, piecesPerCarton: 12);

        Assert.Equal(0, Evaluate(scheme, Audience(), [shortOfBox]).DiscountMinorUnits);
        Assert.Equal(2_400, Evaluate(scheme, Audience(), [twoBoxes]).DiscountMinorUnits);
    }

    [Fact]
    public void Customer_targeting_excludes_other_customers()
    {
        var customerId = Guid.NewGuid();
        Discount scheme = Scheme("cust", DiscountCategory.Cart, 10m);
        DiscountCandidate targeted = Candidate(scheme, customerIds: new HashSet<Guid> { customerId });

        Assert.Equal(0, EvaluateMany([targeted], Audience(customerId: Guid.NewGuid())).DiscountMinorUnits);
        Assert.Equal(1_000, EvaluateMany([targeted], Audience(customerId: customerId)).DiscountMinorUnits);
    }

    [Fact]
    public void Percent_discount_is_capped_by_the_maximum_amount()
    {
        Discount scheme = Scheme("cap", DiscountCategory.Cart, 10m, maxAmount: 500m);

        Assert.Equal(500, Evaluate(scheme, Audience()).DiscountMinorUnits);
    }

    [Fact]
    public void Product_discount_is_attributed_only_to_eligible_lines()
    {
        var productId = Guid.NewGuid();
        Discount scheme = Scheme("item", DiscountCategory.Product, 10m);
        DiscountLine eligible = Line(productId: productId, quantity: 1, unitPrice: 4_000);
        DiscountLine other = Line(quantity: 1, unitPrice: 6_000);
        DiscountEvaluation evaluation = Evaluate(
            scheme,
            Audience(),
            [eligible, other],
            productIds: new HashSet<Guid> { productId });

        AppliedDiscount applied = Assert.Single(evaluation.Applied);
        Assert.Equal(400, applied.AmountMinorUnits);
        Assert.Equal(400, applied.Allocations.Single(x => x.ItemId == eligible.ItemId).AmountMinorUnits);
        Assert.Equal(0, applied.Allocations.Single(x => x.ItemId == other.ItemId).AmountMinorUnits);
    }

    [Fact]
    public void Combo_discount_unlocks_only_after_all_products_are_present()
    {
        var firstProduct = Guid.NewGuid();
        var secondProduct = Guid.NewGuid();
        Discount scheme = Scheme("combo", DiscountCategory.Combo, 10m);
        var products = new HashSet<Guid> { firstProduct, secondProduct };
        DiscountLine first = Line(productId: firstProduct, unitPrice: 1_000);
        DiscountLine second = Line(productId: secondProduct, unitPrice: 1_000);

        Assert.Equal(0, Evaluate(scheme, Audience(), [first], products).DiscountMinorUnits);
        Assert.Equal(200, Evaluate(scheme, Audience(), [first, second], products).DiscountMinorUnits);
    }

    [Fact]
    public void Cart_discount_unlocks_when_an_alternative_crosses_the_minimum_amount()
    {
        Discount scheme = Scheme("cart-min", DiscountCategory.Cart, 10m, minCart: 15_000m);
        DiscountLine baseline = Line(unitPrice: 10_000);
        DiscountLine added = Line(unitPrice: 6_000);

        Assert.Equal(0, Evaluate(scheme, Audience(), [baseline]).DiscountMinorUnits);
        Assert.Equal(1_600, Evaluate(scheme, Audience(), [baseline, added]).DiscountMinorUnits);
    }

    [Fact]
    public void Outsource_keys_do_not_change_the_priced_amount()
    {
        Discount plain = Scheme("erp", DiscountCategory.Cart, 10m);
        Discount keyed = Scheme("erp2", DiscountCategory.Cart, 10m);
        Result stored = keyed.SetOutsourceKeys(1001.5m, 44.125m);

        Assert.True(stored.IsSuccess);
        Assert.Equal(
            Evaluate(plain, Audience()).DiscountMinorUnits,
            Evaluate(keyed, Audience()).DiscountMinorUnits);
        Assert.True(keyed.SetOutsourceKeys(-1m, null).IsFailure);
    }

    [Fact]
    public void Vendor_branch_groups_are_evaluated_separately_then_merged()
    {
        Discount scheme = Scheme("cart", DiscountCategory.Cart, 10m);
        var branchA = Guid.NewGuid();
        var branchB = Guid.NewGuid();
        DiscountEvaluation evaluation = Evaluate(
            scheme,
            Audience(),
            [
                Line(quantity: 1, unitPrice: 10_000, vendorBranchId: branchA),
                Line(quantity: 1, unitPrice: 10_000, vendorBranchId: branchB)
            ]);

        AppliedDiscount applied = Assert.Single(evaluation.Applied);
        Assert.Equal(2_000, applied.AmountMinorUnits);
        Assert.Equal(2, applied.Allocations.Count);
    }

    [Fact]
    public void Volume_discount_applies_only_to_selected_products()
    {
        var selected = Guid.NewGuid();
        Discount scheme = VolumeWithTier(headerValue: 50m, minCart: 0, minQty: 1, maxQty: 0, minAmount: 0, maxAmount: 0, tierValue: 10m);
        DiscountLine selectedLine = Line(productId: selected, quantity: 5, unitPrice: 1_000);
        DiscountLine other = Line(quantity: 5, unitPrice: 1_000);

        Assert.Equal(500, Evaluate(scheme, Audience(), [selectedLine], new HashSet<Guid> { selected }).DiscountMinorUnits);
        Assert.Equal(0, Evaluate(scheme, Audience(), [other], new HashSet<Guid> { selected }).DiscountMinorUnits);
    }

    [Fact]
    public void Product_discount_without_products_applies_to_every_line()
    {
        Discount scheme = Scheme("sku", DiscountCategory.Product, 10m);
        DiscountLine first = Line(productId: Guid.NewGuid(), quantity: 1, unitPrice: 1_000);
        DiscountLine second = Line(productId: Guid.NewGuid(), quantity: 1, unitPrice: 1_000);

        Assert.Equal(100, Evaluate(scheme, Audience(), [first]).DiscountMinorUnits);
        Assert.Equal(100, Evaluate(scheme, Audience(), [second]).DiscountMinorUnits);
    }

    [Fact]
    public void Volume_discount_without_products_applies_to_every_line()
    {
        Discount scheme = VolumeWithTier(headerValue: 50m, minCart: 0, minQty: 1, maxQty: 0, minAmount: 0, maxAmount: 0, tierValue: 10m);
        DiscountLine first = Line(productId: Guid.NewGuid(), quantity: 1, unitPrice: 1_000);
        DiscountLine second = Line(productId: Guid.NewGuid(), quantity: 1, unitPrice: 1_000);

        Assert.Equal(100, Evaluate(scheme, Audience(), [first]).DiscountMinorUnits);
        Assert.Equal(100, Evaluate(scheme, Audience(), [second]).DiscountMinorUnits);
    }

    [Fact]
    public void Volume_discount_without_products_ignores_category_lists()
    {
        Discount scheme = VolumeWithTier(headerValue: 50m, minCart: 0, minQty: 1, maxQty: 0, minAmount: 0, maxAmount: 0, tierValue: 10m);
        var candidate = new DiscountCandidate(
            scheme,
            new HashSet<Guid>(),
            new HashSet<Guid> { Guid.NewGuid() },
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            [.. scheme.Tiers]);
        DiscountLine line = Line(productId: Guid.NewGuid(), quantity: 1, unitPrice: 1_000);

        Assert.Equal(100, EvaluateMany([candidate], Audience(), [line]).DiscountMinorUnits);
    }

    [Fact]
    public void Volume_uses_tier_value_and_bounds_not_header_value_or_cart_minimum()
    {
        Discount scheme = VolumeWithTier(
            headerValue: 50m,
            minCart: 1_000_000m,
            minQty: 2,
            maxQty: 10,
            minAmount: 4_000m,
            maxAmount: 20_000m,
            tierValue: 10m);
        DiscountLine belowTier = Line(quantity: 1, unitPrice: 1_000);
        DiscountLine inTier = Line(quantity: 5, unitPrice: 1_000);

        Assert.Equal(0, Evaluate(scheme, Audience(), [belowTier]).DiscountMinorUnits);
        Assert.Equal(500, Evaluate(scheme, Audience(), [inTier]).DiscountMinorUnits);
    }

    [Fact]
    public void Quantity_capacity_is_allowed_only_on_product_discounts()
    {
        Assert.True(DiscountConfigurationPolicy.Validate(DiscountCategory.Product, null, 5).IsSuccess);
        Assert.True(DiscountConfigurationPolicy.Validate(DiscountCategory.Cart, null, 5).IsFailure);
        Assert.True(DiscountConfigurationPolicy.Validate(DiscountCategory.Payment, null, 0).IsFailure);
    }

    private static DiscountEvaluation Evaluate(
        Discount scheme,
        DiscountAudience audience,
        IReadOnlyList<DiscountLine>? lines = null,
        IReadOnlySet<Guid>? productIds = null)
    {
        return EvaluateMany([Candidate(scheme, productIds)], audience, lines);
    }

    private static DiscountEvaluation EvaluateMany(
        IReadOnlyList<DiscountCandidate> candidates,
        DiscountAudience audience,
        IReadOnlyList<DiscountLine>? lines = null)
    {
        Result<DiscountEvaluation> result = DiscountEngine.Evaluate(lines ?? [Line()], audience, candidates, At);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static DiscountCandidate Candidate(
        Discount scheme,
        IReadOnlySet<Guid>? productIds = null,
        IReadOnlySet<Guid>? customerIds = null)
    {
        return new DiscountCandidate(
            scheme,
            productIds ?? new HashSet<Guid>(),
            new HashSet<Guid>(),
            customerIds ?? new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            [.. scheme.Tiers]);
    }

    private static DiscountAudience Audience(
        Guid? customerId = null,
        Guid? paymentMethodId = null,
        IReadOnlyList<string>? coupons = null)
    {
        return new DiscountAudience(
            customerId,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            paymentMethodId,
            coupons ?? []);
    }

    private static DiscountLine Line(
        Guid? productId = null,
        int quantity = 1,
        long unitPrice = 10_000,
        int piecesPerCarton = 1,
        Guid? vendorBranchId = null)
    {
        return new DiscountLine(
            Guid.NewGuid(),
            productId ?? Guid.NewGuid(),
            null,
            quantity,
            unitPrice,
            piecesPerCarton,
            new HashSet<Guid>(),
            vendorBranchId);
    }

    private static Discount Scheme(
        string code,
        DiscountCategory category,
        decimal percent,
        bool requiresCode = false,
        bool exclusive = false,
        int priority = 1,
        int minQuantity = 0,
        decimal maxAmount = 0,
        decimal minCart = 0,
        DiscountQuantityUnit unit = DiscountQuantityUnit.Piece,
        DateTime? start = null,
        DateTime? end = null)
    {
        Result<Discount> created = Discount.Create(
            code,
            code,
            category,
            PromotionValueKind.Percent,
            percent,
            minCart,
            maxAmount,
            minQuantity,
            exclusive,
            requiresCode,
            priority,
            0,
            start,
            end,
            At);
        Assert.True(created.IsSuccess);
        created.Value.ConfigureMethodAndUnit(null, unit);
        return created.Value;
    }

    private static Discount VolumeWithTier(
        decimal headerValue,
        decimal minCart,
        int minQty,
        int maxQty,
        decimal minAmount,
        decimal maxAmount,
        decimal tierValue)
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
        Result<DiscountTier> tier = DiscountTier.Create(
            created.Value.Id,
            minQty,
            maxQty,
            minAmount,
            maxAmount,
            tierValue);
        Assert.True(tier.IsSuccess);
        Assert.True(created.Value.ReplaceTiers([tier.Value]).IsSuccess);
        return created.Value;
    }
}
