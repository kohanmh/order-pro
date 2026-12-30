using OrderPro.BuildingBlocks.Domain;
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
        Create(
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
        Create(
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

    public static Result<DiscountTier> Create(
        Guid discountId,
        decimal? from,
        decimal? to,
        VolumeTierRewardKind rewardKind,
        decimal? percent,
        decimal? fixedAmount,
        IReadOnlyList<DiscountTierGiftOption>? gifts,
        int order,
        VolumeCalculationBasis basis,
        IReadOnlyList<Guid>? products,
        int? minDistinct = null,
        int? maxDistinct = null)
    {
        int? minQuantity = null;
        int? maxQuantity = null;
        decimal? minCartons = null;
        decimal? maxCartons = null;
        long? minAmount = null;
        long? maxAmount = null;
        switch (basis)
        {
            case VolumeCalculationBasis.Carton:
                minCartons = from;
                maxCartons = to;
                break;
            case VolumeCalculationBasis.Amount:
                minAmount = from is decimal amountFrom ? (long)amountFrom : null;
                maxAmount = to is decimal amountTo ? (long)amountTo : null;
                break;
            case VolumeCalculationBasis.None:
                break;
            default:
                minQuantity = from is decimal quantityFrom ? (int)quantityFrom : null;
                maxQuantity = to is decimal quantityTo ? (int)quantityTo : null;
                break;
        }

        DiscountTierProductCondition[] rows =
        [
            .. (products ?? []).Select(id => new DiscountTierProductCondition(id))
        ];
        return DiscountTier.Create(
            discountId,
            order,
            rewardKind,
            percent,
            fixedAmount,
            gifts,
            rows,
            minQuantity,
            maxQuantity,
            minCartons,
            maxCartons,
            minAmount,
            maxAmount,
            minDistinct,
            maxDistinct);
    }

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
