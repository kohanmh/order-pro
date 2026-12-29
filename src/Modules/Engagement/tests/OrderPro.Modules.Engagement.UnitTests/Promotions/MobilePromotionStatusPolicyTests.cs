using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.Modules.Engagement.UnitTests.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Promotions;

public sealed class MobilePromotionStatusPolicyTests
{
    private static readonly DateTime At = new(2026, 9, 29, 4, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Empty_cart_progress_is_incomplete_not_applied()
    {
        DiscountCandidate candidate = Candidate();
        LadderProgress progress = VolumeIndependentProgressPolicy.Summarize(candidate, [])!;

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
        var productId = Guid.NewGuid();
        DiscountCandidate candidate = Candidate(productId);
        LadderProgress progress = VolumeIndependentProgressPolicy.Summarize(
            candidate,
            [Line(productId, 6, 12)])!;

        Assert.True(progress.ShowProgress);
        Assert.False(progress.IsActive);
        Assert.Equal(50, progress.ProgressPercent);
        Assert.Equal(500, progress.RemainingQuantity);
        Assert.Equal(
            MobilePromotionStatusCodes.ProgressIncomplete,
            MobilePromotionStatusPolicy.ResolveStatusCode(
                candidate,
                [(productId, progress)],
                false,
                null,
                []));
    }

    [Fact]
    public void Quantity_met_without_payment_is_payment_pending()
    {
        var payment = Guid.NewGuid();
        var productId = Guid.NewGuid();
        DiscountCandidate candidate = Candidate(productId, payment);
        LadderProgress progress = VolumeIndependentProgressPolicy.Summarize(
            candidate,
            [Line(productId, 12, 12)])!;

        Assert.True(progress.IsActive);
        Assert.Equal(
            MobilePromotionStatusCodes.QuantityMetPaymentPending,
            MobilePromotionStatusPolicy.ResolveStatusCode(
                candidate,
                [(productId, progress)],
                applied: false,
                paymentMethodId: null,
                couponCodes: []));
    }

    [Fact]
    public void Applied_quote_wins_over_pending_reasons()
    {
        var productId = Guid.NewGuid();
        DiscountCandidate candidate = Candidate(productId, Guid.NewGuid());
        LadderProgress progress = VolumeIndependentProgressPolicy.Summarize(
            candidate,
            [Line(productId, 12, 12)])!;

        Assert.Equal(
            MobilePromotionStatusCodes.Applied,
            MobilePromotionStatusPolicy.ResolveStatusCode(
                candidate,
                [(productId, progress)],
                applied: true,
                paymentMethodId: null,
                couponCodes: []));
    }

    [Fact]
    public void Conditions_met_but_not_applied_uses_explicit_code()
    {
        var productId = Guid.NewGuid();
        DiscountCandidate candidate = Candidate(productId);
        LadderProgress progress = VolumeIndependentProgressPolicy.Summarize(
            candidate,
            [Line(productId, 12, 12)])!;

        Assert.Equal(
            MobilePromotionStatusCodes.ConditionsMetNotApplied,
            MobilePromotionStatusPolicy.ResolveStatusCode(
                candidate,
                [(productId, progress)],
                applied: false,
                paymentMethodId: null,
                couponCodes: []));
    }

    [Fact]
    public void Two_half_cartons_pool_across_tier_products()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        DiscountCandidate candidate = Candidate(first, second: second);
        LadderProgress progress = VolumeIndependentProgressPolicy.Summarize(
            candidate,
            [Line(first, 6, 12), Line(second, 6, 12)])!;

        Assert.True(progress.IsActive);
        Assert.True(MobilePromotionStatusPolicy.IsPurchaseConditionMet(
            candidate.Scheme,
            [(null, progress)]));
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
        var productId = Guid.NewGuid();
        DiscountTier tier = VolumeTierFixtures.Percent(
            created.Value.Id, 0.20m, null, 3m, 1, VolumeCalculationBasis.Carton, productId);
        Assert.True(created.Value.ReplaceTiers([tier]).IsSuccess);
        DiscountCandidate candidate = VolumeTierFixtures.Candidate(created.Value);

        LadderProgress below12 = VolumeIndependentProgressPolicy.Summarize(
            candidate, [Line(productId, 2, 12)])!;
        LadderProgress reach12 = VolumeIndependentProgressPolicy.Summarize(
            candidate, [Line(productId, 3, 12)])!;
        LadderProgress below24 = VolumeIndependentProgressPolicy.Summarize(
            candidate, [Line(productId, 4, 24)])!;
        LadderProgress reach24 = VolumeIndependentProgressPolicy.Summarize(
            candidate, [Line(productId, 5, 24)])!;

        Assert.Equal(3, tier.FirstPiecesForMinimum(12));
        Assert.False(below12.IsActive);
        Assert.True(reach12.IsActive);
        Assert.False(below24.IsActive);
        Assert.True(reach24.IsActive);
    }

    private static DiscountCandidate Candidate(
        Guid? productId = null,
        Guid? paymentMethodId = null,
        Guid? second = null)
    {
        Result<Discount> created = Discount.Create(
            "carton",
            "CARTON",
            DiscountCategory.Volume,
            PromotionValueKind.Percent,
            3m,
            0,
            0,
            1,
            false,
            false,
            1,
            0,
            null,
            null,
            At);
        Assert.True(created.IsSuccess);
        created.Value.ConfigureMethodAndUnit(paymentMethodId, DiscountQuantityUnit.Piece);
        Guid first = productId ?? Guid.NewGuid();
        Guid[] products = second is Guid other ? [first, other] : [first];
        Assert.True(created.Value.ReplaceTiers([
            VolumeTierFixtures.Percent(created.Value.Id, 1m, null, 3m, 1, VolumeCalculationBasis.Carton, products)
        ]).IsSuccess);
        return VolumeTierFixtures.Candidate(created.Value);
    }

    private static DiscountLine Line(Guid productId, int quantity, int piecesPerCarton) =>
        new(Guid.NewGuid(), productId, null, quantity, 1_000, piecesPerCarton, new HashSet<Guid>());
}
