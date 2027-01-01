using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record VolumeTierProgressView(
    Guid TierId,
    int TierOrder,
    string CalculationBasis,
    decimal MinValue,
    decimal? MaxValue,
    decimal CurrentValue,
    decimal RemainingValue,
    int ProgressPercent,
    bool IsEligible,
    bool IsSelected,
    bool ExceededMaximum,
    string RewardText,
    string Status,
    IReadOnlyList<Guid> EligibleProductIds,
    int DistinctProductCount = 0,
    int? MinDistinctProducts = null,
    int? MaxDistinctProducts = null,
    int MissingDistinctProducts = 0,
    int ExcessDistinctProducts = 0,
    bool DistinctSatisfied = true,
    bool PurchaseSatisfied = true,
    int? DistinctProgressPercent = null,
    int? PurchaseProgressPercent = null,
    VolumeTierEligibility? Evaluation = null);

/// <summary>Per-tier progress for schemes whose products and basis live on the tier.</summary>
public static class VolumeIndependentProgressPolicy
{
    public static IReadOnlyList<VolumeTierProgressView> Evaluate(
        DiscountCandidate candidate,
        IReadOnlyList<DiscountLine> lines)
    {
        VolumeTierEligibility[] evaluations =
        [
            .. candidate.Tiers
                .OrderBy(tier => tier.TierOrder)
                .ThenBy(tier => tier.Id)
                .Select(tier => VolumeTierEligibilityEvaluator.Evaluate(candidate.Scheme.Id, tier, lines))
        ];
        VolumeTierEligibility? winner = VolumeTierSelector.SelectWinner(evaluations);
        return
        [
            .. evaluations.Select(item =>
            {
                DiscountTier tier = candidate.Tiers.Single(row => row.Id == item.TierId);
                bool selected = winner is not null && winner.TierId == item.TierId;
                int? purchasePercent = PurchasePercent(item);
                int? distinctPercent = DistinctPercent(item);
                int percent = CombinedPercent(purchasePercent, distinctPercent);
                if (item.ExceededMaximum || !item.IsEligible && percent >= 100)
                {
                    percent = Math.Min(percent, 99);
                }

                string status = "NotEligible";
                if (selected)
                {
                    status = "Selected";
                }
                else if (item.IsEligible)
                {
                    status = "Superseded";
                }
                else if (item.ExceededMaximum)
                {
                    status = "ExceededMaximum";
                }
                else if (item.CurrentValue > 0 || item.DistinctProductCount > 0)
                {
                    status = "InProgress";
                }
                return new VolumeTierProgressView(
                    item.TierId,
                    item.TierOrder,
                    VolumeCalculationBases.ToWire(item.CalculationBasis),
                    item.MinValue,
                    item.MaxValue,
                    item.CurrentValue,
                    item.RemainingValue,
                    percent,
                    item.IsEligible,
                    selected,
                    item.ExceededMaximum,
                    VolumeTierRewardText.Format(tier),
                    status,
                    item.EligibleProductIds,
                    item.DistinctProductCount,
                    item.MinDistinctProducts,
                    item.MaxDistinctProducts,
                    item.MissingDistinctProducts,
                    item.ExcessDistinctProducts,
                    item.DistinctSatisfied,
                    item.PurchaseSatisfied,
                    distinctPercent,
                    purchasePercent,
                    item);
            })
        ];
    }

    public static LadderProgress? Summarize(
        DiscountCandidate candidate,
        IReadOnlyList<DiscountLine> lines)
    {
        IReadOnlyList<VolumeTierProgressView> tiers = Evaluate(candidate, lines);
        if (tiers.Count == 0)
        {
            return null;
        }

        VolumeTierProgressView? selected = tiers.FirstOrDefault(tier => tier.IsSelected);
        VolumeTierProgressView? next = VolumeSuggestedTierPolicy.SelectNext(tiers, lines);
        VolumeTierProgressView focus = next ?? selected ?? tiers[0];
        bool noneBasis = focus.CalculationBasis == "None";
        string unit = noneBasis
            ? "کالای متفاوت"
            : focus.CalculationBasis switch
            {
                "Carton" => "کارتن",
                "Amount" => "ریال",
                _ => "عدد"
            };
        string metric = noneBasis
            ? DiscountProgressMetrics.Quantity
            : focus.CalculationBasis switch
            {
                "Amount" => DiscountProgressMetrics.Amount,
                "Carton" => DiscountProgressMetrics.CartonShare,
                _ => DiscountProgressMetrics.Quantity
            };
        long counted = CountedProgress(noneBasis, focus);
        long? target = TargetProgress(noneBasis, focus);
        long remaining = 0;
        if (next is not null)
        {
            remaining = RemainingProgress(noneBasis, focus, counted, target);
            if (!noneBasis && focus.CalculationBasis == "Carton" && remaining == 0 && focus.RemainingValue > 0)
            {
                remaining = 1;
            }

            if (!noneBasis && focus.PurchaseSatisfied && !focus.DistinctSatisfied)
            {
                remaining = Math.Max(remaining, focus.MissingDistinctProducts);
            }
        }
        return new LadderProgress(
            true,
            selected is not null,
            metric,
            counted,
            unit,
            next is null ? null : target,
            next is null ? string.Empty : next.RewardText,
            next is null ? 0 : remaining,
            next is null && selected is not null ? 100 : focus.ProgressPercent,
            selected is null ? string.Empty : selected.RewardText,
            next?.RewardText ?? string.Empty);
    }

    private static long CountedProgress(bool noneBasis, VolumeTierProgressView focus)
    {
        if (noneBasis)
        {
            return focus.DistinctProductCount;
        }

        return focus.CalculationBasis == "Carton"
            ? (long)decimal.Round(focus.CurrentValue * 1000m, 0, MidpointRounding.AwayFromZero)
            : (long)decimal.Truncate(focus.CurrentValue);
    }

    private static long? TargetProgress(bool noneBasis, VolumeTierProgressView focus)
    {
        if (noneBasis)
        {
            return focus.MinDistinctProducts;
        }

        return focus.CalculationBasis == "Carton"
            ? (long)decimal.Round(focus.MinValue * 1000m, 0, MidpointRounding.AwayFromZero)
            : (long)decimal.Truncate(focus.MinValue);
    }

    private static long RemainingProgress(
        bool noneBasis,
        VolumeTierProgressView focus,
        long counted,
        long? target)
    {
        if (noneBasis)
        {
            return focus.MissingDistinctProducts;
        }

        return focus.CalculationBasis == "Carton"
            ? Math.Max(0, target.GetValueOrDefault() - counted)
            : (long)decimal.Ceiling(Math.Max(0, focus.RemainingValue));
    }

    private static int? PurchasePercent(VolumeTierEligibility item)
    {
        if (item.CalculationBasis == VolumeCalculationBasis.None || item.MinValue <= 0)
        {
            return item.PurchaseSatisfied ? 100 : 0;
        }

        return (int)Math.Min(100, decimal.Truncate(item.CurrentValue / item.MinValue * 100m));
    }

    private static int? DistinctPercent(VolumeTierEligibility item)
    {
        if (item.MinDistinctProducts is not int minimum || minimum <= 0)
        {
            return null;
        }

        return (int)Math.Min(100, decimal.Truncate(item.DistinctProductCount / (decimal)minimum * 100m));
    }

    private static int CombinedPercent(int? purchasePercent, int? distinctPercent)
    {
        if (purchasePercent is int purchase && distinctPercent is int distinct)
        {
            return Math.Min(purchase, distinct);
        }

        return purchasePercent ?? distinctPercent ?? 0;
    }
}
