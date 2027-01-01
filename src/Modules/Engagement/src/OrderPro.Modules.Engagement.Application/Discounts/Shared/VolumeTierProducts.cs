using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

internal static class VolumeTierProducts
{
    public static Guid[] Collect(IReadOnlyList<DiscountTierInput>? tiers) =>
        [.. CollectEligible(tiers).Concat(CollectGifts(tiers)).Distinct()];

    public static Guid[] CollectEligible(IReadOnlyList<DiscountTierInput>? tiers) =>
        [
            .. (tiers ?? [])
                .SelectMany(tier => DiscountTierInputRules.TryReadProducts(tier, out IReadOnlyList<DiscountTierProductCondition> products)
                    ? products.Select(product => product.ProductId)
                    : [])
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];

    public static Guid[] CollectGifts(IReadOnlyList<DiscountTierInput>? tiers) =>
        [
            .. (tiers ?? [])
                .SelectMany(tier => (tier.GiftOptions ?? []).SelectMany(option =>
                    (option.Items ?? []).Select(item => item.ProductId)))
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];

    public static Guid[] CollectEligible(Discount discount) =>
        [
            .. discount.Tiers
                .SelectMany(tier => tier.ProductIds)
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];

    public static Guid[] CollectGifts(Discount discount) =>
        [
            .. discount.Tiers
                .SelectMany(tier => tier.GiftOptions.SelectMany(option =>
                    option.Items.Select(item => item.ProductId)))
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];

    public static Guid[] CollectCarton(IReadOnlyList<DiscountTierInput>? tiers) =>
        [
            .. (tiers ?? [])
                .Where(tier => !string.IsNullOrWhiteSpace(tier.MinCartons) || !string.IsNullOrWhiteSpace(tier.MaxCartons))
                .SelectMany(tier => DiscountTierInputRules.TryReadProducts(tier, out IReadOnlyList<DiscountTierProductCondition> products)
                    ? products.Select(product => product.ProductId)
                    : [])
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];

    public static Guid[] CollectCarton(Discount discount) =>
        [
            .. discount.Tiers
                .Where(tier => tier.HasCartonCondition)
                .SelectMany(tier => tier.ProductIds)
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
}
