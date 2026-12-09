using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Promotions;

public sealed class MobilePromotionStatusPolicyTests
{
    private static readonly DateTime At = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Empty_cart_progress_is_incomplete_not_applied()
    {
        DiscountCandidate candidate = Candidate(Scheme());
        LadderProgress progress = DiscountProgressPolicy.Calculate(
            candidate,
            0,
            12,
            0,
            new HashSet<Guid>())!;

        string code = MobilePromotionStatusPolicy.ResolveStatusCode(
            candidate,
            [(Guid.NewGuid(), progress)],
            applied: false,
            paymentMethodId: null,
            couponCodes: []);

        Assert.Equal(MobilePromotionStatusCodes.ProgressIncomplete, code);
        Assert.False(MobilePromotionStatusPolicy.IsPurchaseConditionMet(
            candidate.Scheme,
            [(Guid.NewGuid(), progress)]));
    }

    [Fact]
    public void Half_carton_shows_incomplete_with_remaining()
    {
        DiscountCandidate candidate = Candidate(Scheme(minimumQuantity: 1));
        LadderProgress progress = DiscountProgressPolicy.Calculate(
            candidate,
            6,
            12,
            0,
            new HashSet<Guid>())!;

        Assert.True(progress.ShowProgress);
        Assert.False(progress.IsActive);
        Assert.Equal(50, progress.ProgressPercent);
        Assert.Equal(6, progress.RemainingQuantity);
        Assert.Equal(
            MobilePromotionStatusCodes.ProgressIncomplete,
            MobilePromotionStatusPolicy.ResolveStatusCode(
                candidate,
                [(Guid.NewGuid(), progress)],
                false,
                null,
                []));
    }

    [Fact]
    public void Quantity_met_without_payment_is_payment_pending()
    {
        var payment = Guid.NewGuid();
        DiscountCandidate candidate = Candidate(Scheme(paymentMethodId: payment));
        LadderProgress progress = DiscountProgressPolicy.Calculate(
            candidate,
            12,
            12,
            0,
            new HashSet<Guid>())!;

        Assert.True(progress.IsActive);
        Assert.Equal(
            MobilePromotionStatusCodes.QuantityMetPaymentPending,
            MobilePromotionStatusPolicy.ResolveStatusCode(
                candidate,
                [(Guid.NewGuid(), progress)],
                applied: false,
                paymentMethodId: null,
                couponCodes: []));
    }

    [Fact]
    public void Applied_quote_wins_over_pending_reasons()
    {
        DiscountCandidate candidate = Candidate(Scheme(paymentMethodId: Guid.NewGuid()));
        LadderProgress progress = DiscountProgressPolicy.Calculate(
            candidate,
            12,
            12,
            0,
            new HashSet<Guid>())!;

        Assert.Equal(
            MobilePromotionStatusCodes.Applied,
            MobilePromotionStatusPolicy.ResolveStatusCode(
                candidate,
                [(Guid.NewGuid(), progress)],
                applied: true,
                paymentMethodId: null,
                couponCodes: []));
    }

    [Fact]
    public void Conditions_met_but_not_applied_uses_explicit_code()
    {
        DiscountCandidate candidate = Candidate(Scheme());
        LadderProgress progress = DiscountProgressPolicy.Calculate(
            candidate,
            12,
            12,
            0,
            new HashSet<Guid>())!;

        Assert.Equal(
            MobilePromotionStatusCodes.ConditionsMetNotApplied,
            MobilePromotionStatusPolicy.ResolveStatusCode(
                candidate,
                [(Guid.NewGuid(), progress)],
                applied: false,
                paymentMethodId: null,
                couponCodes: []));
    }

    [Fact]
    public void Two_half_cartons_do_not_merge_across_products()
    {
        DiscountCandidate candidate = Candidate(Scheme(minimumQuantity: 1), productIds: [Guid.NewGuid(), Guid.NewGuid()]);
        Guid first = candidate.ProductIds.ElementAt(0);
        Guid second = candidate.ProductIds.ElementAt(1);

        LadderProgress a = DiscountProgressPolicy.Calculate(candidate, 6, 12, 0, new HashSet<Guid> { first, second })!;
        LadderProgress b = DiscountProgressPolicy.Calculate(candidate, 6, 12, 0, new HashSet<Guid> { first, second })!;

        Assert.False(a.IsActive);
        Assert.False(b.IsActive);
        Assert.False(MobilePromotionStatusPolicy.IsPurchaseConditionMet(
            candidate.Scheme,
            [(first, a), (second, b)]));
    }

    [Fact]
    public void Fraction_tier_one_fifth_requires_orderable_pieces()
    {
        Result<Discount> created = Discount.Create(
            "box",
            "BOX",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            3m,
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
        created.Value.ConfigureMethodAndUnit(null, DiscountQuantityUnit.Carton);
        Result<DiscountTier> tier = DiscountTier.Create(
            created.Value.Id,
            0.20m,
            null,
            0m,
            0m,
            3m);
        Assert.True(tier.IsSuccess);

        // 0.20 carton: 2/12 < 0.20 < 3/12; 4/24 < 0.20 ≤ 5/24 (exact share, not AwayFromZero).
        LadderProgress below12 = LadderProgressPolicy.Calculate(created.Value, [tier.Value], 2, 12)!;
        LadderProgress reach12 = LadderProgressPolicy.Calculate(created.Value, [tier.Value], 3, 12)!;
        LadderProgress below24 = LadderProgressPolicy.Calculate(created.Value, [tier.Value], 4, 24)!;
        LadderProgress reach24 = LadderProgressPolicy.Calculate(created.Value, [tier.Value], 5, 24)!;

        Assert.Equal(3, tier.Value.FirstPiecesForMinimum(12));
        Assert.False(below12.IsActive);
        Assert.True(reach12.IsActive);
        Assert.False(below24.IsActive);
        Assert.True(reach24.IsActive);
    }

    private static Discount Scheme(
        int minimumQuantity = 1,
        Guid? paymentMethodId = null)
    {
        Result<Discount> created = Discount.Create(
            "carton",
            "CARTON",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            3m,
            0,
            0,
            minimumQuantity,
            false,
            false,
            1,
            0,
            null,
            null,
            At);
        Assert.True(created.IsSuccess);
        created.Value.ConfigureMethodAndUnit(paymentMethodId, DiscountQuantityUnit.Carton);
        return created.Value;
    }

    private static DiscountCandidate Candidate(
        Discount scheme,
        IEnumerable<Guid>? productIds = null) =>
        new(
            scheme,
            (productIds ?? []).ToHashSet(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            Array.Empty<DiscountTier>());
}
