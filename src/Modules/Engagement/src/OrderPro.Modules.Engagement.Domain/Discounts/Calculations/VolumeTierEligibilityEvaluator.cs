using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record VolumeTierEligibility(
    Guid DiscountId,
    Guid TierId,
    int TierOrder,
    VolumeCalculationBasis CalculationBasis,
    decimal MinValue,
    decimal? MaxValue,
    decimal CurrentValue,
    decimal RemainingValue,
    bool IsEligible,
    bool ExceededMaximum,
    VolumeTierRewardKind RewardType,
    decimal? RewardValue,
    IReadOnlyList<Guid> EligibleProductIds,
    IReadOnlyList<Guid> EligibleLineIds,
    string ReasonCode);

public static class VolumeTierEligibilityEvaluator
{
    public static VolumeTierEligibility Evaluate(
        Guid discountId,
        DiscountTier tier,
        IReadOnlyList<DiscountLine> scope)
    {
        Guid[] productIds = [.. tier.ProductIds];
        if (productIds.Length == 0)
        {
            return Ineligible(discountId, tier, 0, 0, "TierHasNoProducts");
        }

        HashSet<Guid> productSet = productIds.ToHashSet();
        DiscountLine[] scoped =
        [
            .. scope.Where(line => productSet.Contains(line.ProductId))
        ];
        if (tier.CalculationBasis == VolumeCalculationBasis.Carton
            && scoped.Any(line => line.PiecesPerCarton <= 0))
        {
            return Ineligible(
                discountId,
                tier,
                0,
                tier.ThresholdFrom,
                "InvalidPackaging",
                productIds,
                [.. scoped.Select(line => line.ItemId)]);
        }

        DiscountLine[] eligible = scoped;
        VolumeTierMetric metric = VolumeTierMetricCalculator.Measure(tier, eligible);
        if (!metric.IsValid)
        {
            return Ineligible(
                discountId,
                tier,
                metric.DisplayValue,
                tier.ThresholdFrom,
                metric.ReasonCode ?? "InvalidMetric",
                productIds,
                [.. eligible.Select(line => line.ItemId)]);
        }

        bool belowMinimum = metric.CompareTo(tier.ThresholdFrom) < 0;
        bool exceededMaximum = tier.ThresholdTo is decimal ceiling && metric.CompareTo(ceiling) > 0;
        bool eligibleNow = !belowMinimum && !exceededMaximum && eligible.Length > 0;
        string reason = "Eligible";
        if (eligible.Length == 0)
        {
            reason = "NoEligibleLines";
        }
        else if (exceededMaximum)
        {
            reason = "ExceededMaximum";
        }
        else if (belowMinimum)
        {
            reason = "BelowMinimum";
        }

        return new VolumeTierEligibility(
            discountId,
            tier.Id,
            tier.TierOrder,
            tier.CalculationBasis,
            tier.ThresholdFrom,
            tier.ThresholdTo,
            metric.DisplayValue,
            metric.RemainingTo(tier.ThresholdFrom),
            eligibleNow,
            exceededMaximum,
            tier.RewardKind,
            RewardValue(tier),
            productIds,
            [.. eligible.Select(line => line.ItemId)],
            reason);
    }

    private static VolumeTierEligibility Ineligible(
        Guid discountId,
        DiscountTier tier,
        decimal current,
        decimal remaining,
        string reason,
        IReadOnlyList<Guid>? productIds = null,
        IReadOnlyList<Guid>? lineIds = null) =>
        new(
            discountId,
            tier.Id,
            tier.TierOrder,
            tier.CalculationBasis,
            tier.ThresholdFrom,
            tier.ThresholdTo,
            current,
            remaining,
            false,
            false,
            tier.RewardKind,
            RewardValue(tier),
            productIds ?? [.. tier.ProductIds],
            lineIds ?? [],
            reason);

    private static decimal? RewardValue(DiscountTier tier) => tier.RewardKind switch
    {
        VolumeTierRewardKind.Percent => tier.Percent,
        VolumeTierRewardKind.FixedAmount => tier.FixedAmount,
        _ => null
    };
}
