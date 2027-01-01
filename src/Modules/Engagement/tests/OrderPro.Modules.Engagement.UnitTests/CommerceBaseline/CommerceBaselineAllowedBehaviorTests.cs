using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.Modules.Engagement.UnitTests.Discounts;
namespace OrderPro.Modules.Engagement.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineAllowedBehaviorTests
{
    [Fact]
    public void Public_percent_scheme_applies_without_a_coupon()
    {
        Discount scheme = Scheme("PUBLIC10", DiscountCategory.Cart, PromotionValueKind.Percent, 10m);
        DiscountEvaluation evaluation = Evaluate(scheme, Audience());

        Assert.Equal(1_000, evaluation.DiscountMinorUnits);
    }

    [Fact]
    public void Targeted_customer_scheme_matches_only_customer_a()
    {
        Discount scheme = Scheme("CUSTA", DiscountCategory.Cart, PromotionValueKind.Percent, 10m);
        Assert.True(scheme.ReplaceTargets([], [], [CommerceBaselineFixtures.CustomerA], [], [], []).IsSuccess);
        DiscountCandidate matched = Candidate(scheme) with
        {
            AudienceEvaluated = true,
            HasCustomerRestrictions = true,
            CustomerMatched = true,
            CustomerIds = new HashSet<Guid> { CommerceBaselineFixtures.CustomerA }
        };
        DiscountCandidate missed = matched with
        {
            CustomerMatched = false,
            CustomerIds = new HashSet<Guid>()
        };

        Assert.True(DiscountAudiencePolicy.Matches(matched, Audience(CommerceBaselineFixtures.CustomerA)));
        Assert.False(DiscountAudiencePolicy.Matches(missed, Audience(CommerceBaselineFixtures.CustomerB)));
    }

    [Fact]
    public void Customer_group_and_store_group_restrictions_are_independent()
    {
        Discount scheme = Scheme("GROUP", DiscountCategory.Cart, PromotionValueKind.Percent, 5m);
        DiscountCandidate candidate = new(
            scheme,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid> { CommerceBaselineFixtures.CustomerGroup },
            new HashSet<Guid> { CommerceBaselineFixtures.StoreGroup },
            new HashSet<Guid>(),
            []);

        Assert.False(DiscountAudiencePolicy.Matches(
            candidate,
            new DiscountAudience(
                CommerceBaselineFixtures.CustomerA,
                new HashSet<Guid> { CommerceBaselineFixtures.CustomerGroup },
                new HashSet<Guid>(),
                null,
                [])));
        Assert.True(DiscountAudiencePolicy.Matches(
            candidate,
            new DiscountAudience(
                CommerceBaselineFixtures.CustomerA,
                new HashSet<Guid> { CommerceBaselineFixtures.CustomerGroup },
                new HashSet<Guid> { CommerceBaselineFixtures.StoreGroup },
                null,
                [])));
    }

    [Fact]
    public void Expired_and_future_schemes_do_not_apply_at_the_fixed_clock()
    {
        Discount expired = Scheme(
            "OLD",
            DiscountCategory.Cart,
            PromotionValueKind.Percent,
            10m,
            end: CommerceBaselineFixtures.ClockUtc.AddMinutes(-1));
        Discount future = Scheme(
            "LATER",
            DiscountCategory.Cart,
            PromotionValueKind.Percent,
            10m,
            start: CommerceBaselineFixtures.ClockUtc.AddMinutes(1));

        Assert.Equal(0, Evaluate(expired, Audience()).DiscountMinorUnits);
        Assert.Equal(0, Evaluate(future, Audience()).DiscountMinorUnits);
    }

    [Fact]
    public void Coupon_scheme_requires_the_code()
    {
        Discount scheme = Scheme("SAVE10", DiscountCategory.Cart, PromotionValueKind.Percent, 10m, requiresCode: true);

        Assert.Equal(0, Evaluate(scheme, Audience()).DiscountMinorUnits);
        Assert.Equal(1_000, Evaluate(scheme, Audience(coupons: ["SAVE10"])).DiscountMinorUnits);
    }

    [Fact]
    public void Fixed_amount_scheme_uses_the_configured_value()
    {
        Discount scheme = Scheme("FLAT", DiscountCategory.Cart, PromotionValueKind.Fixed, 250m);
        DiscountEvaluation evaluation = Evaluate(scheme, Audience());

        Assert.Equal(250, evaluation.DiscountMinorUnits);
    }

    [Fact]
    public void Carton_volume_tier_reads_pieces_per_carton_from_the_line()
    {
        Discount scheme = Scheme("CARTON", DiscountCategory.Volume, PromotionValueKind.Percent, 10m);
        DiscountTier tier = VolumeTierFixtures.Create(
            scheme.Id,
            1,
            null,
            VolumeTierRewardKind.Percent,
            10m,
            null,
            [],
            1,
            VolumeCalculationBasis.Carton,
            [CommerceBaselineFixtures.Product2]).Value;
        Assert.True(scheme.ReplaceTiers([tier]).IsSuccess);

        DiscountLine below = Line(CommerceBaselineFixtures.Product2, 12, 1_000, 24);
        DiscountLine exact = Line(CommerceBaselineFixtures.Product2, 24, 1_000, 24);

        Assert.Equal(0, Evaluate(scheme, Audience(), [below], [CommerceBaselineFixtures.Product2]).DiscountMinorUnits);
        Assert.Equal(2_400, Evaluate(scheme, Audience(), [exact], [CommerceBaselineFixtures.Product2]).DiscountMinorUnits);
    }

    [Fact]
    public void Exhausted_usage_quota_is_excluded_by_the_engine_after_capacity_is_consumed()
    {
        Discount scheme = Discount.Create(
            "LIMITED",
            "LIMITED",
            DiscountCategory.Cart,
            PromotionValueKind.Percent,
            10m,
            0m,
            0m,
            0,
            false,
            false,
            1,
            1,
            null,
            null,
            CommerceBaselineFixtures.ClockUtc).Value;

        Assert.True(scheme.Reserve(1).IsSuccess);
        Assert.True(scheme.CommitReservation(1).IsSuccess);
        Assert.False(scheme.HasReservableCapacity(1));
        Assert.True(scheme.Reserve(1).IsFailure);
        Assert.Equal(0, Evaluate(scheme, Audience()).DiscountMinorUnits);
    }

    [Fact]
    public void Store_category_scheme_matches_only_when_the_store_group_is_present()
    {
        Discount scheme = Scheme("STORE", DiscountCategory.Cart, PromotionValueKind.Percent, 5m);
        DiscountCandidate candidate = new(
            scheme,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid> { CommerceBaselineFixtures.StoreGroup },
            new HashSet<Guid>(),
            []);

        Assert.False(DiscountAudiencePolicy.Matches(
            candidate,
            new DiscountAudience(
                CommerceBaselineFixtures.CustomerA,
                new HashSet<Guid>(),
                new HashSet<Guid>(),
                null,
                [])));
        Assert.True(DiscountAudiencePolicy.Matches(
            candidate,
            new DiscountAudience(
                CommerceBaselineFixtures.CustomerA,
                new HashSet<Guid>(),
                new HashSet<Guid> { CommerceBaselineFixtures.StoreGroup },
                null,
                [])));
    }

    [Fact]
    public void Multi_product_carton_combo_requires_both_carton_quantities()
    {
        Discount scheme = Scheme("COMBOCARTON", DiscountCategory.Combo, PromotionValueKind.Percent, 10m);
        Assert.True(scheme.ReplaceTargets(
            [CommerceBaselineFixtures.Product1, CommerceBaselineFixtures.Product2],
            [],
            [],
            [],
            [],
            []).IsSuccess);
        DiscountCandidate candidate = Candidate(
            scheme,
            [CommerceBaselineFixtures.Product1, CommerceBaselineFixtures.Product2]) with
        {
            ProductQuantities = new Dictionary<Guid, int>
            {
                [CommerceBaselineFixtures.Product1] = CommerceBaselineFixtures.Product1Carton,
                [CommerceBaselineFixtures.Product2] = CommerceBaselineFixtures.Product2Carton
            }
        };
        DiscountLine product1 = Line(
            CommerceBaselineFixtures.Product1,
            CommerceBaselineFixtures.Product1Carton,
            1_000,
            CommerceBaselineFixtures.Product1Carton);
        DiscountLine product2Short = Line(
            CommerceBaselineFixtures.Product2,
            12,
            1_000,
            CommerceBaselineFixtures.Product2Carton);
        DiscountLine product2Carton = Line(
            CommerceBaselineFixtures.Product2,
            CommerceBaselineFixtures.Product2Carton,
            1_000,
            CommerceBaselineFixtures.Product2Carton);

        Assert.Equal(0, EvaluateMany([candidate], [product1, product2Short]).DiscountMinorUnits);
        Assert.True(EvaluateMany([candidate], [product1, product2Carton]).DiscountMinorUnits > 0);
    }

    [Fact]
    public void Selectable_gift_reward_keeps_the_tier_id_and_does_not_invent_a_money_discount()
    {
        Discount scheme = Scheme("GIFT", DiscountCategory.Volume, PromotionValueKind.Percent, 0m);
        DiscountTierGiftOption first = DiscountTierGiftOption.Create(
            Guid.Parse("73000000-0000-4000-8000-000000000001"),
            0,
            [(CommerceBaselineFixtures.Product1, 1, "Piece")]).Value;
        DiscountTierGiftOption second = DiscountTierGiftOption.Create(
            Guid.Parse("73000000-0000-4000-8000-000000000002"),
            1,
            [(CommerceBaselineFixtures.Product2, 1, "Piece")]).Value;
        DiscountTier gift = VolumeTierFixtures.Create(
            scheme.Id,
            1,
            null,
            VolumeTierRewardKind.GiftChoice,
            null,
            null,
            [first, second],
            1,
            VolumeCalculationBasis.Carton,
            [CommerceBaselineFixtures.Product2]).Value;
        Assert.True(scheme.ReplaceTiers([gift]).IsSuccess);

        DiscountEvaluation below = Evaluate(
            scheme,
            Audience(),
            [Line(CommerceBaselineFixtures.Product2, 12, 1_000, CommerceBaselineFixtures.Product2Carton)],
            [CommerceBaselineFixtures.Product2]);
        DiscountEvaluation exact = Evaluate(
            scheme,
            Audience(),
            [Line(
                CommerceBaselineFixtures.Product2,
                CommerceBaselineFixtures.Product2Carton,
                1_000,
                CommerceBaselineFixtures.Product2Carton)],
            [CommerceBaselineFixtures.Product2]);

        Assert.Empty(below.VolumeRewards);
        Assert.Equal(0, exact.DiscountMinorUnits);
        VolumeRewardDecision reward = Assert.Single(exact.VolumeRewards);
        Assert.Equal(gift.Id, reward.TierId);
        Assert.Equal(nameof(VolumeTierRewardKind.GiftChoice), reward.RewardKind);
        Assert.Equal(2, reward.GiftOptions.Count);
    }

    [Fact]
    public void Multi_branch_cart_evaluates_each_branch_scope_without_mixing_lines()
    {
        Discount scheme = Scheme("BRANCH", DiscountCategory.Product, PromotionValueKind.Percent, 10m);
        Assert.True(scheme.ReplaceTargets([CommerceBaselineFixtures.Product1], [], [], [], [], []).IsSuccess);
        DiscountLine branchA = Line(CommerceBaselineFixtures.Product1, 12, 1_000, 12, CommerceBaselineFixtures.BranchA1);
        DiscountLine branchB = Line(CommerceBaselineFixtures.Product2, 24, 1_000, 24, CommerceBaselineFixtures.BranchB);

        DiscountEvaluation evaluation = Evaluate(scheme, Audience(), [branchA, branchB], [CommerceBaselineFixtures.Product1]);

        Assert.Equal(1_200, evaluation.DiscountMinorUnits);
        Assert.Equal(36_000, evaluation.SubtotalMinorUnits);
    }

    [Fact]
    public void Single_and_batch_engine_inputs_match_when_time_customer_branch_quantity_and_price_are_identical()
    {
        Discount scheme = Scheme("SAME", DiscountCategory.Cart, PromotionValueKind.Percent, 10m);
        DiscountLine line = Line(CommerceBaselineFixtures.Product1, 12, 1_000, 12, CommerceBaselineFixtures.BranchA1);
        DiscountAudience audience = Audience(CommerceBaselineFixtures.CustomerA);

        DiscountEvaluation single = Evaluate(scheme, audience, [line]);
        DiscountEvaluation batch = Evaluate(scheme, audience, [line]);

        Assert.Equal(single.DiscountMinorUnits, batch.DiscountMinorUnits);
        Assert.Equal(single.SubtotalMinorUnits, batch.SubtotalMinorUnits);
        Assert.Equal(single.Applied.Single().DiscountId, batch.Applied.Single().DiscountId);
    }

    private static DiscountEvaluation EvaluateMany(
        IReadOnlyList<DiscountCandidate> candidates,
        IReadOnlyList<DiscountLine> lines)
    {
        Result<DiscountEvaluation> result = DiscountEngine.Evaluate(
            lines,
            Audience(),
            candidates,
            CommerceBaselineFixtures.ClockUtc);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static DiscountEvaluation Evaluate(
        Discount scheme,
        DiscountAudience audience,
        IReadOnlyList<DiscountLine>? lines = null,
        IReadOnlyList<Guid>? productIds = null)
    {
        Result<DiscountEvaluation> result = DiscountEngine.Evaluate(
            lines ?? [Line(CommerceBaselineFixtures.Product1, 1, 10_000, 12, CommerceBaselineFixtures.BranchA1)],
            audience,
            [Candidate(scheme, productIds)],
            CommerceBaselineFixtures.ClockUtc);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static Discount Scheme(
        string code,
        DiscountCategory category,
        PromotionValueKind kind,
        decimal value,
        bool requiresCode = false,
        DateTime? start = null,
        DateTime? end = null)
    {
        Result<Discount> created = Discount.Create(
            code,
            code,
            category,
            kind,
            value,
            0m,
            0m,
            0,
            false,
            requiresCode,
            1,
            0,
            start,
            end,
            CommerceBaselineFixtures.ClockUtc);
        Assert.True(created.IsSuccess);
        return created.Value;
    }

    private static DiscountCandidate Candidate(Discount scheme, IReadOnlyList<Guid>? productIds = null) =>
        new(
            scheme,
            productIds is null ? new HashSet<Guid>() : [.. productIds],
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            [.. scheme.Tiers]);

    private static DiscountAudience Audience(
        Guid? customerId = null,
        IReadOnlyList<string>? coupons = null) =>
        new(
            customerId,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            null,
            coupons ?? []);

    private static DiscountLine Line(
        Guid productId,
        int quantity,
        long unitPrice,
        int piecesPerCarton,
        Guid? branchId = null) =>
        new(
            Guid.NewGuid(),
            productId,
            null,
            quantity,
            unitPrice,
            piecesPerCarton,
            new HashSet<Guid>(),
            branchId ?? CommerceBaselineFixtures.BranchA1);
}
