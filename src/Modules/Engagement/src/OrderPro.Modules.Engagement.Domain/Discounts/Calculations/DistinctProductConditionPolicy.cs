namespace OrderPro.Modules.Engagement.Domain.Discounts;

/// <summary>
/// Counts distinct Catalog ProductIds on already-eligible purchase lines.
/// Duplicate cart rows for the same product count once. Empty ids and
/// non-positive quantities are ignored.
/// </summary>
public static class DistinctProductConditionPolicy
{
    public static DistinctProductEvaluation Evaluate(
        IReadOnlyList<DiscountLine> eligibleLines,
        int? minimumCount,
        int? maximumCount)
    {
        int current = Count(eligibleLines);
        bool minimumSatisfied = minimumCount is null || current >= minimumCount.Value;
        bool maximumSatisfied = maximumCount is null || current <= maximumCount.Value;
        int missing = minimumCount is int min ? Math.Max(0, min - current) : 0;
        int excess = maximumCount is int max ? Math.Max(0, current - max) : 0;
        return new DistinctProductEvaluation(
            current,
            minimumCount,
            maximumCount,
            missing,
            excess,
            minimumSatisfied,
            maximumSatisfied,
            minimumSatisfied && maximumSatisfied);
    }

    public static int Count(IReadOnlyList<DiscountLine> eligibleLines)
    {
        if (eligibleLines.Count == 0)
        {
            return 0;
        }

        var seen = new HashSet<Guid>();
        foreach (DiscountLine line in eligibleLines)
        {
            if (line.ProductId == Guid.Empty || line.Quantity <= 0)
            {
                continue;
            }

            seen.Add(line.ProductId);
        }

        return seen.Count;
    }
}
