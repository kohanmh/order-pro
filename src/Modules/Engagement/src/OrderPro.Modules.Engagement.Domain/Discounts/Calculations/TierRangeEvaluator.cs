using System.Numerics;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class TierRangeEvaluator
{
    public static TierRangeCondition Evaluate(long actual, int? minimum, int? maximum)
    {
        long? min = minimum;
        long? max = maximum;
        return Evaluate(actual, min, max);
    }

    public static TierRangeCondition Evaluate(long actual, long? minimum, long? maximum)
    {
        if (minimum is null && maximum is null)
        {
            return new TierRangeCondition(null, null, actual, 0, 0, TierConditionStatus.NotConfigured);
        }

        bool below = minimum is long min && actual < min;
        bool above = maximum is long max && actual > max;
        decimal remaining = minimum is long required ? Math.Max(0, required - actual) : 0;
        decimal excess = maximum is long ceiling ? Math.Max(0, actual - ceiling) : 0;
        return new TierRangeCondition(minimum, maximum, actual, remaining, excess, ResolveStatus(below, above));
    }

    public static TierRangeCondition EvaluateCarton(
        BigInteger numerator,
        BigInteger denominator,
        decimal? minimum,
        decimal? maximum,
        bool available)
    {
        decimal current = denominator > 0
            ? PositiveFractionMath.ToDisplayDecimal(numerator, denominator, 1_000_000)
            : 0;
        if (!available)
        {
            return new TierRangeCondition(minimum, maximum, current, 0, 0, TierConditionStatus.Unavailable);
        }

        if (minimum is null && maximum is null)
        {
            return new TierRangeCondition(null, null, current, 0, 0, TierConditionStatus.NotConfigured);
        }

        if (denominator <= 0)
        {
            return new TierRangeCondition(minimum, maximum, current, 0, 0, TierConditionStatus.Unavailable);
        }

        bool below = minimum is decimal min && PositiveFractionMath.Compare(numerator, denominator, min) < 0;
        bool above = maximum is decimal max && PositiveFractionMath.Compare(numerator, denominator, max) > 0;
        decimal remaining = 0;
        decimal excess = 0;
        if (below && minimum is decimal required)
        {
            remaining = Math.Max(0, required - current);
        }

        if (above && maximum is decimal ceiling)
        {
            excess = Math.Max(0, current - ceiling);
        }

        return new TierRangeCondition(minimum, maximum, current, remaining, excess, ResolveStatus(below, above));
    }

    private static TierConditionStatus ResolveStatus(bool below, bool above)
    {
        if (below)
        {
            return TierConditionStatus.BelowMinimum;
        }

        if (above)
        {
            return TierConditionStatus.AboveMaximum;
        }

        return TierConditionStatus.Satisfied;
    }
}
