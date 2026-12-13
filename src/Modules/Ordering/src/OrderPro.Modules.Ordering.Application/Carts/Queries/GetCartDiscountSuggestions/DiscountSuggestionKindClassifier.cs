using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

/// <summary>
/// Classifies a confirmed suggestion from baseline vs target quote allocations.
/// Next-tier requires an existing cart line to gain discount at a better tier/rate —
/// not merely more quantity at the same rate.
/// </summary>
internal static class DiscountSuggestionKindClassifier
{
    internal sealed record LineState(
        Guid ItemId,
        bool IsExisting,
        decimal TaxPercent,
        decimal? BaselineTierPercent,
        long? BaselineTierFixedMinorUnits,
        decimal? TargetTierPercent,
        long? TargetTierFixedMinorUnits,
        long BaselineDiscountMinorUnits,
        long TargetDiscountMinorUnits);

    public static string Classify(IReadOnlyList<LineState> lines)
    {
        bool existingImprovedAtNewTier = lines.Any(line =>
            line.IsExisting
            && line.TargetDiscountMinorUnits > line.BaselineDiscountMinorUnits
            && HasTierOrRateAdvance(line));

        if (existingImprovedAtNewTier)
        {
            return CartDiscountSuggestionKinds.NextTier;
        }

        return CartDiscountSuggestionKinds.IndependentDiscount;
    }

    public static bool HasTierOrRateAdvance(LineState line)
    {
        if (line.TargetDiscountMinorUnits <= line.BaselineDiscountMinorUnits)
        {
            return false;
        }

        if (line.BaselineTierPercent is decimal baselinePercent
            && line.TargetTierPercent is decimal targetPercent
            && targetPercent > baselinePercent)
        {
            return true;
        }

        if (line.BaselineTierFixedMinorUnits is long baselineFixed
            && line.TargetTierFixedMinorUnits is long targetFixed
            && targetFixed > baselineFixed)
        {
            return true;
        }

        // Existing line had no discount and now receives one (new scheme / first tier).
        if (line.BaselineDiscountMinorUnits <= 0 && line.TargetDiscountMinorUnits > 0)
        {
            return true;
        }

        // Same tier percent/fixed (or unknown tiers): more units at the same rate is not next-tier.
        if (line.BaselineTierPercent is decimal samePercent
            && line.TargetTierPercent is decimal sameTarget
            && samePercent == sameTarget)
        {
            return false;
        }

        if (line.BaselineTierFixedMinorUnits is long sameFixed
            && line.TargetTierFixedMinorUnits is long sameTargetFixed
            && sameFixed == sameTargetFixed)
        {
            return false;
        }

        // Tier metadata missing: treat proportional same-rate growth as not next-tier.
        if (line.BaselineDiscountMinorUnits > 0
            && line.TargetDiscountMinorUnits > line.BaselineDiscountMinorUnits
            && line.BaselineTierPercent is null
            && line.TargetTierPercent is null
            && line.BaselineTierFixedMinorUnits is null
            && line.TargetTierFixedMinorUnits is null)
        {
            return false;
        }

        return line.TargetDiscountMinorUnits > line.BaselineDiscountMinorUnits
            && (line.TargetTierPercent is not null || line.TargetTierFixedMinorUnits is not null);
    }

    public static IReadOnlyList<LineState> BuildLineStates(
        CheckoutDiscountQuote baseline,
        CheckoutDiscountQuote target,
        IReadOnlyList<(Guid ItemId, bool IsExisting, decimal TaxPercent)> lines)
    {
        Dictionary<Guid, long> baselineByItem = SumByItem(baseline);
        Dictionary<Guid, long> targetByItem = SumByItem(target);
        Dictionary<Guid, (decimal? Percent, long? Fixed)> baselineTierByItem = BestTierByItem(baseline);
        Dictionary<Guid, (decimal? Percent, long? Fixed)> targetTierByItem = BestTierByItem(target);

        return lines.Select(line =>
        {
            baselineTierByItem.TryGetValue(line.ItemId, out (decimal? Percent, long? Fixed) baselineTier);
            targetTierByItem.TryGetValue(line.ItemId, out (decimal? Percent, long? Fixed) targetTier);
            return new LineState(
                line.ItemId,
                line.IsExisting,
                line.TaxPercent,
                baselineTier.Percent,
                baselineTier.Fixed,
                targetTier.Percent,
                targetTier.Fixed,
                baselineByItem.GetValueOrDefault(line.ItemId),
                targetByItem.GetValueOrDefault(line.ItemId));
        }).ToArray();
    }

    private static Dictionary<Guid, long> SumByItem(CheckoutDiscountQuote quote) =>
        quote.Applied
            .SelectMany(discount => discount.Allocations)
            .GroupBy(allocation => allocation.ItemId)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.AmountMinorUnits));

    private static Dictionary<Guid, (decimal? Percent, long? Fixed)> BestTierByItem(
        CheckoutDiscountQuote quote)
    {
        var map = new Dictionary<Guid, (decimal? Percent, long? Fixed)>();
        foreach (AppliedCheckoutDiscount discount in quote.Applied)
        {
            foreach (DiscountAllocation allocation in discount.Allocations)
            {
                if (!map.TryGetValue(allocation.ItemId, out (decimal? Percent, long? Fixed) existing))
                {
                    map[allocation.ItemId] = (discount.AppliedTierPercent, discount.AppliedTierFixedAmountMinorUnits);
                    continue;
                }

                decimal existingScore = existing.Percent ?? 0m;
                decimal nextScore = discount.AppliedTierPercent ?? 0m;
                long existingFixed = existing.Fixed ?? 0L;
                long nextFixed = discount.AppliedTierFixedAmountMinorUnits ?? 0L;
                if (nextScore > existingScore || nextFixed > existingFixed)
                {
                    map[allocation.ItemId] = (discount.AppliedTierPercent, discount.AppliedTierFixedAmountMinorUnits);
                }
            }
        }

        return map;
    }
}
