namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

internal static class VolumeTierProducts
{
    public static Guid[] Collect(IReadOnlyList<DiscountTierInput>? tiers) =>
        [
            .. (tiers ?? [])
                .SelectMany(tier => (tier.ProductIds ?? [])
                    .Concat((tier.GiftOptions ?? []).SelectMany(option =>
                        (option.Items ?? []).Select(item => item.ProductId))))
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
}
