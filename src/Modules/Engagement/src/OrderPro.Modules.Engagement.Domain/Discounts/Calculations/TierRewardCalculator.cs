using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record TierRewardResult(
    long AmountMinorUnits,
    IReadOnlyList<DiscountLine> RewardLines,
    long RewardLinesTotal);

public static class TierRewardCalculator
{
    public static TierRewardResult Calculate(
        Discount discount,
        DiscountTier tier,
        IReadOnlyList<DiscountLine> scope,
        VolumeTierEligibility evaluation)
    {
        HashSet<Guid> rewardIds = [.. evaluation.RewardLineIds];
        DiscountLine[] rewardLines = [.. scope.Where(line => rewardIds.Contains(line.ItemId))];
        long rewardTotal = rewardLines.Sum(line => line.TotalMinorUnits);
        if (tier.RewardKind == VolumeTierRewardKind.GiftChoice)
        {
            return new TierRewardResult(0, rewardLines, rewardTotal);
        }

        long amount = tier.RewardKind switch
        {
            VolumeTierRewardKind.Percent => checked((long)decimal.Round(
                rewardTotal * Math.Min(100m, tier.Percent ?? 0m) / 100m,
                0,
                MidpointRounding.AwayFromZero)),
            VolumeTierRewardKind.FixedAmount => checked((long)decimal.Round(
                tier.FixedAmount ?? 0m,
                0,
                MidpointRounding.AwayFromZero)),
            _ => 0
        };
        if (discount.MaximumDiscountAmount > 0)
        {
            amount = Math.Min(amount, checked((long)discount.MaximumDiscountAmount));
        }

        amount = Math.Min(amount, rewardTotal);
        return new TierRewardResult(amount, rewardLines, rewardTotal);
    }
}
