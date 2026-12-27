namespace OrderPro.Modules.Engagement.Domain.Discounts;

/// <summary>
/// Chooses the next suggested tier by the lowest additional purchase amount.
/// The winning tier remains the highest eligible TierOrder.
/// </summary>
public static class VolumeSuggestedTierPolicy
{
    public static VolumeTierProgressView? SelectNext(
        IReadOnlyList<VolumeTierProgressView> tiers,
        IReadOnlyList<DiscountLine> lines)
    {
        VolumeTierProgressView? selected = null;
        foreach (VolumeTierProgressView tier in tiers)
        {
            if (tier.IsSelected)
            {
                selected = tier;
                break;
            }
        }

        List<VolumeTierProgressView> open = [];
        foreach (VolumeTierProgressView tier in tiers)
        {
            if (tier.IsEligible || tier.ExceededMaximum)
            {
                continue;
            }

            if (selected is not null && tier.TierOrder <= selected.TierOrder)
            {
                continue;
            }

            open.Add(tier);
        }

        if (open.Count == 0)
        {
            return null;
        }

        VolumeTierProgressView? cheapest = null;
        long cheapestCost = long.MaxValue;
        bool anyPriced = false;
        foreach (VolumeTierProgressView tier in open)
        {
            long? cost = AdditionalPurchaseMinorUnits(tier, lines);
            if (cost is not long value)
            {
                continue;
            }

            anyPriced = true;
            if (cheapest is null
                || value < cheapestCost
                || (value == cheapestCost && tier.TierOrder < cheapest.TierOrder))
            {
                cheapest = tier;
                cheapestCost = value;
            }
        }

        if (anyPriced)
        {
            return cheapest;
        }

        VolumeTierProgressView fallback = open[0];
        foreach (VolumeTierProgressView tier in open)
        {
            if (tier.TierOrder < fallback.TierOrder)
            {
                fallback = tier;
            }
        }

        return fallback;
    }

    internal static long? AdditionalPurchaseMinorUnits(
        VolumeTierProgressView tier,
        IReadOnlyList<DiscountLine> lines)
    {
        if (tier.RemainingValue <= 0)
        {
            return 0;
        }

        if (string.Equals(tier.CalculationBasis, "Amount", StringComparison.Ordinal)
            || string.Equals(tier.CalculationBasis, "Rial", StringComparison.Ordinal))
        {
            return (long)decimal.Ceiling(tier.RemainingValue);
        }

        HashSet<Guid> products = [.. tier.EligibleProductIds];
        long? best = null;
        foreach (DiscountLine line in lines)
        {
            if (!products.Contains(line.ProductId) || line.UnitPriceMinorUnits <= 0)
            {
                continue;
            }

            decimal units;
            if (string.Equals(tier.CalculationBasis, "Carton", StringComparison.Ordinal))
            {
                if (line.PiecesPerCarton <= 0)
                {
                    continue;
                }

                units = decimal.Ceiling(tier.RemainingValue * line.PiecesPerCarton);
            }
            else
            {
                units = decimal.Ceiling(tier.RemainingValue);
            }

            if (units <= 0 || units > int.MaxValue)
            {
                continue;
            }

            long cost = checked((long)units * line.UnitPriceMinorUnits);
            best = best is null ? cost : Math.Min(best.Value, cost);
        }

        return best;
    }
}
