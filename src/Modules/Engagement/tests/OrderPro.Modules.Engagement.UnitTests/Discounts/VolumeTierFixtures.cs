using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

internal static class VolumeTierFixtures
{
    public static DiscountTier Percent(
        Guid discountId,
        decimal from,
        decimal? to,
        decimal percent,
        int order,
        VolumeCalculationBasis basis,
        params Guid[] products) =>
        DiscountTier.Create(
            discountId,
            from,
            to,
            VolumeTierRewardKind.Percent,
            percent,
            null,
            [],
            order,
            basis,
            products).Value;

    public static DiscountTier Fixed(
        Guid discountId,
        decimal from,
        decimal? to,
        decimal amount,
        int order,
        VolumeCalculationBasis basis,
        params Guid[] products) =>
        DiscountTier.Create(
            discountId,
            from,
            to,
            VolumeTierRewardKind.FixedAmount,
            null,
            amount,
            [],
            order,
            basis,
            products).Value;

    public static DiscountTier Reward(
        Guid discountId,
        decimal from,
        decimal? to,
        decimal value,
        int order,
        VolumeCalculationBasis basis,
        params Guid[] products) =>
        value > 100m
            ? Fixed(discountId, from, to, value, order, basis, products)
            : Percent(discountId, from, to, value, order, basis, products);

    public static DiscountCandidate Candidate(Discount discount) =>
        new(
            discount,
            discount.VolumeProductIds(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            [.. discount.Tiers]);
}
