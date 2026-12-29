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
    string ReasonCode,
    int DistinctProductCount = 0,
    int? MinDistinctProducts = null,
    int? MaxDistinctProducts = null,
    int MissingDistinctProducts = 0,
    int ExcessDistinctProducts = 0,
    bool DistinctSatisfied = true,
    bool PurchaseSatisfied = true);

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
            .. scope.Where(line =>
                productSet.Contains(line.ProductId)
                && line.ProductId != Guid.Empty
                && line.Quantity > 0)
        ];
        if (tier.CalculationBasis == VolumeCalculationBasis.Carton
            && scoped.Any(line => line.PiecesPerCarton <= 0))
        {
            DistinctProductEvaluation invalidDistinct = DistinctProductConditionPolicy.Evaluate(
                scoped,
                tier.MinDistinctProducts,
                tier.MaxDistinctProducts);
            return Ineligible(
                discountId,
                tier,
                0,
                tier.EffectiveMinimum,
                "InvalidPackaging",
                productIds,
                [.. scoped.Select(line => line.ItemId)],
                invalidDistinct);
        }

        DiscountLine[] eligible = scoped;
        DistinctProductEvaluation distinct = DistinctProductConditionPolicy.Evaluate(
            eligible,
            tier.MinDistinctProducts,
            tier.MaxDistinctProducts);
        VolumeTierMetric metric = VolumeTierMetricCalculator.Measure(tier, eligible);
        if (!metric.IsValid)
        {
            return Ineligible(
                discountId,
                tier,
                metric.DisplayValue,
                tier.EffectiveMinimum,
                metric.ReasonCode ?? "InvalidMetric",
                productIds,
                [.. eligible.Select(line => line.ItemId)],
                distinct);
        }

        bool purchaseRequired = tier.HasPurchaseThreshold;
        bool belowMinimum = purchaseRequired
            && tier.ThresholdFrom is decimal minimum
            && metric.CompareTo(minimum) < 0;
        bool exceededPurchaseMaximum = purchaseRequired
            && tier.ThresholdTo is decimal ceiling
            && metric.CompareTo(ceiling) > 0;
        bool purchaseSatisfied = !purchaseRequired || !belowMinimum && !exceededPurchaseMaximum;
        bool exceededDistinctMaximum = !distinct.MaximumSatisfied;
        bool eligibleNow = eligible.Length > 0
            && purchaseSatisfied
            && distinct.IsSatisfied;
        string reason = "Eligible";
        if (eligible.Length == 0)
        {
            reason = "NoEligibleLines";
        }
        else if (exceededPurchaseMaximum)
        {
            reason = "ExceededMaximum";
        }
        else if (exceededDistinctMaximum)
        {
            reason = "ExceededMaximumDistinctProducts";
        }
        else if (belowMinimum)
        {
            reason = "BelowMinimum";
        }
        else if (!distinct.MinimumSatisfied)
        {
            reason = "BelowMinimumDistinctProducts";
        }

        decimal remaining = purchaseRequired && tier.ThresholdFrom is decimal from
            ? metric.RemainingTo(from)
            : distinct.MissingCount;

        return new VolumeTierEligibility(
            discountId,
            tier.Id,
            tier.TierOrder,
            tier.CalculationBasis,
            tier.EffectiveMinimum,
            tier.ThresholdTo,
            metric.DisplayValue,
            remaining,
            eligibleNow,
            exceededPurchaseMaximum || exceededDistinctMaximum,
            tier.RewardKind,
            RewardValue(tier),
            productIds,
            [.. eligible.Select(line => line.ItemId)],
            reason,
            distinct.CurrentCount,
            distinct.MinimumCount,
            distinct.MaximumCount,
            distinct.MissingCount,
            distinct.ExcessCount,
            distinct.IsSatisfied,
            purchaseSatisfied);
    }

    private static VolumeTierEligibility Ineligible(
        Guid discountId,
        DiscountTier tier,
        decimal current,
        decimal remaining,
        string reason,
        IReadOnlyList<Guid>? productIds = null,
        IReadOnlyList<Guid>? lineIds = null,
        DistinctProductEvaluation? distinct = null) =>
        new(
            discountId,
            tier.Id,
            tier.TierOrder,
            tier.CalculationBasis,
            tier.EffectiveMinimum,
            tier.ThresholdTo,
            current,
            remaining,
            false,
            false,
            tier.RewardKind,
            RewardValue(tier),
            productIds ?? [.. tier.ProductIds],
            lineIds ?? [],
            reason,
            distinct?.CurrentCount ?? 0,
            distinct?.MinimumCount ?? tier.MinDistinctProducts,
            distinct?.MaximumCount ?? tier.MaxDistinctProducts,
            distinct?.MissingCount ?? 0,
            distinct?.ExcessCount ?? 0,
            distinct?.IsSatisfied ?? !tier.HasDistinctProductBounds,
            false);

    private static decimal? RewardValue(DiscountTier tier) => tier.RewardKind switch
    {
        VolumeTierRewardKind.Percent => tier.Percent,
        VolumeTierRewardKind.FixedAmount => tier.FixedAmount,
        _ => null
    };
}
