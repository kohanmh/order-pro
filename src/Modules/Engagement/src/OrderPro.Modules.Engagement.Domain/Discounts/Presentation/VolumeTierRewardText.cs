using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class VolumeTierRewardText
{
    public static string Format(DiscountTier tier) => tier.RewardKind switch
    {
        VolumeTierRewardKind.FixedAmount => $"{tier.FixedAmount.GetValueOrDefault():0} ریال",
        VolumeTierRewardKind.GiftChoice => "جایزه کالایی",
        _ => $"{tier.Percent.GetValueOrDefault():0.##}٪"
    };
}
