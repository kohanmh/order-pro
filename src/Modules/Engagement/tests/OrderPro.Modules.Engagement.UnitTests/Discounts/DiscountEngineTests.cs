using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.BuildingBlocks.Domain;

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
        scheme.ConfigurePaymentMethod(methodId);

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
    public void Quantity_unit_wire_values_are_piece_and_carton()
    {
        Assert.True(DiscountQuantityUnits.TryParse("Piece", out DiscountQuantityUnit piece));
        Assert.Equal(DiscountQuantityUnit.Piece, piece);

        Assert.True(DiscountQuantityUnits.TryParse("Carton", out DiscountQuantityUnit carton));
        Assert.Equal(DiscountQuantityUnit.Carton, carton);
        Assert.False(DiscountQuantityUnits.TryParse("Box", out _));
        Assert.Throws<FormatException>(() => DiscountQuantityUnits.Parse("Box"));

        Assert.False(DiscountQuantityUnits.TryParse("Bag", out _));
        Assert.Throws<FormatException>(() => DiscountQuantityUnits.Parse(null));
        Assert.Throws<FormatException>(() => DiscountQuantityUnits.Parse(""));
    }

    [Fact]
    public void Piece_volume_counts_base_units_not_packaging()
    {
        var productId = Guid.NewGuid();
        Discount scheme = Scheme(
            "vol",
            DiscountCategory.Volume,
            10m,
            minQuantity: 12);
        Assert.True(scheme.ReplaceTiers([
            VolumeTierFixtures.Percent(scheme.Id, 12, null, 10m, 1, VolumeCalculationBasis.Unit, productId)
        ]).IsSuccess);
        DiscountLine shortOfMin = Line(productId: productId, quantity: 10, piecesPerCarton: 12);
        DiscountLine meetsMin = Line(productId: productId, quantity: 24, unitPrice: 1_000, piecesPerCarton: 12);

        Assert.Equal(0, Evaluate(scheme, Audience(), [shortOfMin]).DiscountMinorUnits);
        Assert.Equal(2_400, Evaluate(scheme, Audience(), [meetsMin]).DiscountMinorUnits);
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
    public void Combo_discount_requires_the_exact_quantity_configured_for_each_product()
    {
        var firstProduct = Guid.NewGuid();
        var secondProduct = Guid.NewGuid();
        Discount scheme = Scheme("combo-quantity", DiscountCategory.Combo, 10m);
        var products = new HashSet<Guid> { firstProduct, secondProduct };
        var quantities = new Dictionary<Guid, int>
        {
            [firstProduct] = 2,
            [secondProduct] = 0
        };
        DiscountCandidate candidate = Candidate(scheme, products, productQuantities: quantities);

        Assert.Equal(0, EvaluateMany(
            [candidate],
            Audience(),
            [Line(productId: firstProduct, quantity: 1), Line(productId: secondProduct, quantity: 5)])
            .DiscountMinorUnits);
        Assert.True(EvaluateMany(
            [candidate],
            Audience(),
            [Line(productId: firstProduct, quantity: 2), Line(productId: secondProduct, quantity: 5)])
            .DiscountMinorUnits > 0);
        Assert.Equal(0, EvaluateMany(
            [candidate],
            Audience(),
            [Line(productId: firstProduct, quantity: 3), Line(productId: secondProduct, quantity: 5)])
            .DiscountMinorUnits);
    }

    [Fact]
    public void Combo_discount_matches_required_products_across_vendor_branches()
    {
        var coffeeId = Guid.NewGuid();
        var teaId = Guid.NewGuid();
        var juiceId = Guid.NewGuid();
        Discount scheme = Scheme("cross-branch-combo", DiscountCategory.Combo, 15m);
        var quantities = new Dictionary<Guid, int>
        {
            [coffeeId] = 3,
            [teaId] = 2,
            [juiceId] = 0
        };
        var firstBranch = Guid.NewGuid();
        var secondBranch = Guid.NewGuid();
        DiscountEvaluation evaluation = EvaluateMany(
            [Candidate(scheme, quantities.Keys.ToHashSet(), productQuantities: quantities)],
            Audience(),
            [
                Line(coffeeId, quantity: 3, unitPrice: 7_000, vendorBranchId: firstBranch),
                Line(teaId, quantity: 2, unitPrice: 9_000, vendorBranchId: firstBranch),
                Line(juiceId, quantity: 1, unitPrice: 8_000, vendorBranchId: secondBranch)
            ]);

        AppliedDiscount applied = Assert.Single(evaluation.Applied);
        Assert.Equal(7_050, applied.AmountMinorUnits);
        Assert.Equal(3, applied.Allocations.Count(allocation => allocation.AmountMinorUnits > 0));
    }

    [Fact]
    public void Conditional_combo_counts_distinct_products_and_rejects_missing_required_or_excess_matches()
    {
        Guid[] products = [.. Enumerable.Range(0, 10).Select(_ => Guid.NewGuid())];
        var rules = new ComboDiscountRules(4, 6, ComboRewardScope.QualifiedProducts,
            [
                new ComboProductCondition(products[0], true, ComboQuantityComparison.AtLeast, 2),
                new ComboProductCondition(products[1], false, ComboQuantityComparison.Exact, 1),
                .. products.Skip(2).Select(id => new ComboProductCondition(id, false, ComboQuantityComparison.AnyPositive, null))
            ]);
        Discount scheme = Scheme("conditional-combo", DiscountCategory.Combo, 3m);
        Assert.True(scheme.ReplaceTargets(products, [], [], [], [], []).IsSuccess);
        Assert.True(scheme.ConfigureComboRules(rules).IsSuccess);
        DiscountCandidate candidate = Candidate(scheme, products.ToHashSet());

        DiscountLine[] optional = [.. products.Skip(2).Select(id => Line(id, unitPrice: 1_000))];
        DiscountLine required = Line(products[0], quantity: 3, unitPrice: 1_000);
        DiscountLine outside = Line(unitPrice: 50_000);
        Assert.Equal(0, EvaluateMany([candidate], Audience(), [required, .. optional.Take(2)]).DiscountMinorUnits);
        Assert.Equal(180, EvaluateMany([candidate], Audience(), [required, .. optional.Take(3), outside]).DiscountMinorUnits);
        Assert.Equal(240, EvaluateMany([candidate], Audience(), [required, .. optional.Take(5)]).DiscountMinorUnits);
        Assert.Equal(0, EvaluateMany([candidate], Audience(), [required, .. optional.Take(6)]).DiscountMinorUnits);

        DiscountLine[] insufficient = [required with { Quantity = 1 }, .. optional.Take(4)];
        ComboQualification insufficientProgress = rules.Evaluate(insufficient);
        Assert.Equal(4, insufficientProgress.QualifiedCount);
        Assert.False(insufficientProgress.RequiredMet);
        Assert.Equal(ComboProductConditionStatus.AddQuantity, insufficientProgress.Products[0].Status);
        Assert.Equal(0, EvaluateMany([candidate], Audience(), insufficient).DiscountMinorUnits);

        DiscountLine[] split =
        [
            required with { Quantity = 1, VendorBranchId = Guid.NewGuid() },
            Line(products[0], unitPrice: 1_000, vendorBranchId: Guid.NewGuid()),
            .. optional.Take(3)
        ];
        Assert.Equal(4, rules.Evaluate(split).QualifiedCount);
        Assert.Equal(150, EvaluateMany([candidate], Audience(), split).DiscountMinorUnits);

        DiscountLine excessiveOptional = Line(products[1], quantity: 2, unitPrice: 1_000);
        DiscountLine[] basket = [required, excessiveOptional, .. optional.Take(3)];
        Assert.Equal(ComboProductConditionStatus.ReduceQuantity, rules.Evaluate(basket).Products[1].Status);
        Assert.Equal(180, EvaluateMany([candidate], Audience(), basket).DiscountMinorUnits);
        Assert.True(scheme.ConfigureComboRules(rules with { RewardScope = ComboRewardScope.AllPresentProducts }).IsSuccess);
        Assert.Equal(240, EvaluateMany([candidate], Audience(), basket).DiscountMinorUnits);
    }

    [Fact]
    public void Conditional_fixed_combo_is_applied_once_and_only_to_rewarded_lines()
    {
        Guid[] products = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        Result<Discount> created = Discount.Create("fixed combo", "fixed-combo", DiscountCategory.Combo,
            PromotionValueKind.Fixed, 700, 0, 500, 0, false, false, 1, 0, null, null, At);
        Assert.True(created.IsSuccess);
        Discount scheme = created.Value;
        Assert.True(scheme.ReplaceTargets(products, [], [], [], [], []).IsSuccess);
        Assert.True(scheme.ConfigureComboRules(new ComboDiscountRules(2, null, ComboRewardScope.QualifiedProducts,
            [
                new ComboProductCondition(products[0], false, ComboQuantityComparison.Exact, 1),
                new ComboProductCondition(products[1], false, ComboQuantityComparison.AnyPositive, null),
                new ComboProductCondition(products[2], false, ComboQuantityComparison.AnyPositive, null)
            ])).IsSuccess);
        var unqualifiedItemId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        DiscountLine[] lines =
        [
            Line(products[0], quantity: 2, vendorBranchId: Guid.NewGuid()) with { ItemId = unqualifiedItemId },
            Line(products[1], vendorBranchId: Guid.NewGuid()),
            Line(products[2], vendorBranchId: Guid.NewGuid())
        ];
        DiscountEvaluation result = Evaluate(scheme, Audience(), lines, products.ToHashSet());
        AppliedDiscount applied = Assert.Single(result.Applied);
        Assert.Equal(500, applied.AmountMinorUnits);
        Assert.Equal(applied.AmountMinorUnits, applied.Allocations.Sum(line => line.AmountMinorUnits));
        Assert.DoesNotContain(applied.Allocations, line => line.ItemId == unqualifiedItemId && line.AmountMinorUnits > 0);
    }

    [Fact]
    public void Gift_combo_offers_whole_options_only_after_purchase_qualifies_without_a_money_discount()
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var giftId = Guid.NewGuid();
        var optionId = Guid.NewGuid();
        Result<Discount> created = Discount.Create("gift combo", "GIFT-COMBO", DiscountCategory.Combo,
            PromotionValueKind.Percent, 0, 0, 0, 0, false, false, 1, 0, null, null, At);
        Assert.True(created.IsSuccess);
        Discount scheme = created.Value;
        Assert.True(scheme.ReplaceTargets([firstId, secondId], [], [], [], [], []).IsSuccess);
        var rules = new ComboDiscountRules(1, null, ComboRewardScope.QualifiedProducts,
            [
                new ComboProductCondition(firstId, true, ComboQuantityComparison.AnyPositive, null),
                new ComboProductCondition(secondId, true, ComboQuantityComparison.Exact, 1)
            ], "GiftChoice", [new ComboGiftOption(optionId, [new ComboGiftItem(giftId, 2, "عدد")])]);
        Assert.True(scheme.ConfigureComboRules(rules).IsSuccess);
        DiscountCandidate candidate = Candidate(scheme, new HashSet<Guid> { firstId, secondId });
        DiscountLine first = Line(firstId, unitPrice: 1_000);
        DiscountLine second = Line(secondId, unitPrice: 1_000, vendorBranchId: first.VendorBranchId);

        DiscountEvaluation partial = EvaluateMany([candidate], Audience(), [first]);
        Assert.Empty(partial.VolumeRewards);

        DiscountEvaluation complete = EvaluateMany([candidate], Audience(), [first, second]);
        Assert.Equal(0, complete.DiscountMinorUnits);
        Assert.Empty(complete.Applied);
        VolumeRewardDecision reward = Assert.Single(complete.VolumeRewards);
        Assert.Equal(scheme.Id, reward.DiscountId);
        Assert.Equal(optionId, Assert.Single(reward.GiftOptions).OptionId);
        Assert.Equal(2, Assert.Single(reward.GiftOptions[0].Items).Quantity);

        DiscountEvaluation excessive = EvaluateMany([candidate], Audience(),
            [first, second with { Quantity = 2 }]);
        Assert.Empty(excessive.VolumeRewards);

        DiscountEvaluation acrossBranches = EvaluateMany([candidate], Audience(),
            [first, second with { VendorBranchId = Guid.NewGuid() }]);
        Assert.Single(acrossBranches.VolumeRewards);
    }

    [Fact]
    public void Gift_combo_rejects_empty_options_and_nonpositive_item_quantity()
    {
        var productId = Guid.NewGuid();
        var giftId = Guid.NewGuid();
        var optionId = Guid.NewGuid();
        ComboDiscountRules rules = new(1, null, ComboRewardScope.QualifiedProducts,
            [new ComboProductCondition(productId, true, ComboQuantityComparison.AnyPositive, null)],
            "GiftChoice", []);
        Assert.False(rules.IsValid(new HashSet<Guid> { productId }));
        Assert.False((rules with
        {
            GiftOptions = [new ComboGiftOption(optionId, [new ComboGiftItem(giftId, 0, "عدد")])]
        }).IsValid(new HashSet<Guid> { productId }));
        Assert.True((rules with
        {
            GiftOptions = [new ComboGiftOption(optionId, [new ComboGiftItem(giftId, 1, "عدد")])]
        }).IsValid(new HashSet<Guid> { productId }));
    }

    [Fact]
    public void Gift_combo_options_keep_their_ids_and_items_in_the_stored_json_contract()
    {
        var productId = Guid.NewGuid();
        var optionId = Guid.NewGuid();
        var giftId = Guid.NewGuid();
        ComboDiscountRules rules = new(1, null, ComboRewardScope.QualifiedProducts,
            [new ComboProductCondition(productId, true, ComboQuantityComparison.AnyPositive, null)],
            "GiftChoice", [new ComboGiftOption(optionId, [new ComboGiftItem(giftId, 3, "عدد")])]);

        string json = System.Text.Json.JsonSerializer.Serialize(rules);
        ComboDiscountRules restored = Assert.IsType<ComboDiscountRules>(
            System.Text.Json.JsonSerializer.Deserialize<ComboDiscountRules>(json));

        Assert.True(restored.IsValid(new HashSet<Guid> { productId }));
        Assert.Equal(optionId, Assert.Single(restored.GiftOptions!).OptionId);
        Assert.Equal(3, Assert.Single(restored.GiftOptions![0].Items).Quantity);
    }

    [Fact]
    public void Stacked_combo_keeps_its_percent_equal_across_eligible_lines()
    {
        var coffeeId = Guid.NewGuid();
        var teaId = Guid.NewGuid();
        Discount volume = VolumeWithTier(
            headerValue: 7m,
            minCart: 0,
            minQty: 1,
            maxQty: 3,
            tierValue: 7m,
            priority: 2,
            productId: coffeeId);
        Discount combo = Scheme("combo-stack", DiscountCategory.Combo, 15m);
        DiscountLine coffee = Line(productId: coffeeId, quantity: 3, unitPrice: 7_000);
        DiscountLine tea = Line(productId: teaId, quantity: 2, unitPrice: 9_000);
        DiscountEvaluation evaluation = EvaluateMany(
            [
                Candidate(volume, new HashSet<Guid> { coffeeId }),
                Candidate(
                    combo,
                    new HashSet<Guid> { coffeeId, teaId },
                    productQuantities: new Dictionary<Guid, int>
                    {
                        [coffeeId] = 3,
                        [teaId] = 2
                    })
            ],
            Audience(),
            [coffee, tea]);

        AppliedDiscount comboApplied = Assert.Single(
            evaluation.Applied,
            item => item.DiscountId == combo.Id);
        Assert.Equal(
            3_150,
            comboApplied.Allocations.Single(x => x.ItemId == coffee.ItemId).AmountMinorUnits);
        Assert.Equal(
            2_700,
            comboApplied.Allocations.Single(x => x.ItemId == tea.ItemId).AmountMinorUnits);
        Assert.Equal(7_320, evaluation.DiscountMinorUnits);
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
    public void Cart_discount_progress_uses_the_current_cart_subtotal()
    {
        Discount scheme = Scheme("cart-progress", DiscountCategory.Cart, 10m, minCart: 20_000m);
        LadderProgress? progress = DiscountProgressPolicy.Calculate(
            Candidate(scheme),
            0,
            0,
            5_000,
            new HashSet<Guid>());

        Assert.NotNull(progress);
        Assert.True(progress.ShowProgress);
        Assert.False(progress.IsActive);
        Assert.Equal(DiscountProgressMetrics.Amount, progress.Metric);
        Assert.Equal(5_000, progress.CountedQuantity);
        Assert.Equal(20_000, progress.TargetQuantity);
        Assert.Equal(15_000, progress.RemainingQuantity);
        Assert.Equal(25, progress.ProgressPercent);
        Assert.Equal("ریال", progress.UnitLabel);
    }

    [Fact]
    public void Combo_discount_progress_counts_distinct_required_products_in_the_cart()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        Discount scheme = Scheme("combo-progress", DiscountCategory.Combo, 12m);
        LadderProgress? progress = DiscountProgressPolicy.Calculate(
            Candidate(scheme, new HashSet<Guid> { first, second }),
            0,
            0,
            0,
            new HashSet<Guid> { first });

        Assert.NotNull(progress);
        Assert.True(progress.ShowProgress);
        Assert.False(progress.IsActive);
        Assert.Equal(DiscountProgressMetrics.Items, progress.Metric);
        Assert.Equal(1, progress.CountedQuantity);
        Assert.Equal(2, progress.TargetQuantity);
        Assert.Equal(1, progress.RemainingQuantity);
        Assert.Equal(50, progress.ProgressPercent);
        Assert.Equal("کالا", progress.UnitLabel);
    }

    [Fact]
    public void Discount_without_a_measurable_threshold_is_active_without_progress()
    {
        Discount scheme = Scheme("cart-auto", DiscountCategory.Cart, 8m);
        LadderProgress? progress = DiscountProgressPolicy.Calculate(
            Candidate(scheme),
            0,
            0,
            0,
            new HashSet<Guid>());

        Assert.NotNull(progress);
        Assert.False(progress.ShowProgress);
        Assert.True(progress.IsActive);
        Assert.Equal(DiscountProgressMetrics.None, progress.Metric);
        Assert.Equal(100, progress.ProgressPercent);
        Assert.Equal("8٪", progress.ActiveLabel);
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
        Discount scheme = VolumeWithTier(headerValue: 50m, minCart: 0, minQty: 1, maxQty: 0, tierValue: 10m, productId: selected);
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
    public void Volume_discount_without_tier_products_applies_to_no_line()
    {
        Discount scheme = VolumeWithTier(headerValue: 50m, minCart: 0, minQty: 1, maxQty: 0, tierValue: 10m);
        DiscountLine first = Line(productId: Guid.NewGuid(), quantity: 1, unitPrice: 1_000);
        DiscountLine second = Line(productId: Guid.NewGuid(), quantity: 1, unitPrice: 1_000);

        Assert.Equal(0, Evaluate(scheme, Audience(), [first]).DiscountMinorUnits);
        Assert.Equal(0, Evaluate(scheme, Audience(), [second]).DiscountMinorUnits);
    }

    [Fact]
    public void Volume_discount_uses_tier_products_and_ignores_category_lists()
    {
        var productId = Guid.NewGuid();
        Discount scheme = VolumeWithTier(headerValue: 50m, minCart: 0, minQty: 1, maxQty: 0, tierValue: 10m, productId: productId);
        var candidate = new DiscountCandidate(
            scheme,
            new HashSet<Guid>(),
            new HashSet<Guid> { Guid.NewGuid() },
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            [.. scheme.Tiers]);
        DiscountLine line = Line(productId: productId, quantity: 1, unitPrice: 1_000);

        Assert.Equal(100, EvaluateMany([candidate], Audience(), [line]).DiscountMinorUnits);
    }

    [Fact]
    public void Volume_uses_tier_value_and_bounds_not_header_value_or_cart_minimum()
    {
        var productId = Guid.NewGuid();
        Discount scheme = VolumeWithTier(
            headerValue: 50m,
            minCart: 1_000_000m,
            minQty: 2,
            maxQty: 10,
            tierValue: 10m,
            productId: productId);
        DiscountLine belowTier = Line(productId: productId, quantity: 1, unitPrice: 1_000);
        DiscountLine inTier = Line(productId: productId, quantity: 5, unitPrice: 1_000);

        Assert.Equal(0, Evaluate(scheme, Audience(), [belowTier]).DiscountMinorUnits);
        Assert.Equal(0, Evaluate(scheme, Audience(), [inTier]).DiscountMinorUnits);

        Discount withoutCartMinimum = VolumeWithTier(
            headerValue: 50m,
            minCart: 0m,
            minQty: 2,
            maxQty: 10,
            tierValue: 10m,
            productId: productId);
        Assert.Equal(500, Evaluate(withoutCartMinimum, Audience(), [inTier]).DiscountMinorUnits);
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
        IReadOnlySet<Guid>? customerIds = null,
        IReadOnlyDictionary<Guid, int>? productQuantities = null)
    {
        return new DiscountCandidate(
            scheme,
            productIds ?? new HashSet<Guid>(),
            new HashSet<Guid>(),
            customerIds ?? new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            [.. scheme.Tiers],
            productQuantities);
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
        
        return created.Value;
    }

    private static Discount VolumeWithTier(
        decimal headerValue,
        decimal minCart,
        int minQty,
        int maxQty,
        decimal tierValue,
        int priority = 1,
        Guid? productId = null)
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
            priority,
            0,
            null,
            null,
            At);
        Assert.True(created.IsSuccess);
        if (productId is Guid selected)
        {
            DiscountTier tier = VolumeTierFixtures.Reward(
                created.Value.Id,
                minQty,
                maxQty == 0 ? null : maxQty,
                tierValue,
                1,
                VolumeCalculationBasis.Unit,
                selected);
            Assert.True(created.Value.ReplaceTiers([tier]).IsSuccess);
        }

        return created.Value;
    }
}
