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
    IReadOnlyList<Guid> EligibleProductIds);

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
                int percent = item.MinValue <= 0
                    ? 0
                    : (int)Math.Min(100, decimal.Truncate(item.CurrentValue / item.MinValue * 100m));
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
                else if (item.CurrentValue > 0)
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
                    item.EligibleProductIds);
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
        VolumeTierProgressView? next = tiers
            .Where(tier => !tier.IsEligible && !tier.ExceededMaximum && (selected is null || tier.TierOrder > selected.TierOrder))
            .OrderBy(tier => tier.TierOrder)
            .FirstOrDefault();
        VolumeTierProgressView focus = next ?? selected ?? tiers[0];
        string unit = focus.CalculationBasis switch
        {
            "Carton" => "کارتن",
            "Amount" => "ریال",
            _ => "عدد"
        };
        string metric = focus.CalculationBasis switch
        {
            "Amount" => DiscountProgressMetrics.Amount,
            "Carton" => DiscountProgressMetrics.CartonShare,
            _ => DiscountProgressMetrics.Quantity
        };
        long counted = focus.CalculationBasis == "Carton"
            ? (long)decimal.Round(focus.CurrentValue * 1000m, 0, MidpointRounding.AwayFromZero)
            : (long)decimal.Truncate(focus.CurrentValue);
        long? target = focus.CalculationBasis == "Carton"
            ? (long)decimal.Round(focus.MinValue * 1000m, 0, MidpointRounding.AwayFromZero)
            : (long)decimal.Truncate(focus.MinValue);
        long remaining = 0;
        if (next is not null)
        {
            remaining = focus.CalculationBasis == "Carton"
                ? Math.Max(0, target.GetValueOrDefault() - counted)
                : (long)decimal.Ceiling(Math.Max(0, focus.RemainingValue));
            if (focus.CalculationBasis == "Carton" && remaining == 0 && focus.RemainingValue > 0)
            {
                remaining = 1;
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
}
