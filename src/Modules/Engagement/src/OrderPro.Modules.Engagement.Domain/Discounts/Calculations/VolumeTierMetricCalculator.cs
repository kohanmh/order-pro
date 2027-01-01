using System.Numerics;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

/// <summary>
/// Compatibility facade over the four independent purchase metrics.
/// Carton shares stay unrounded until display.
/// </summary>
public static class VolumeTierMetricCalculator
{
    public static VolumeTierMetric Measure(
        DiscountTiers.DiscountTier tier,
        IReadOnlyList<DiscountLine> eligible)
    {
        Dictionary<Guid, AggregatedTierProduct> purchases =
            TierProductConditionEvaluator.Aggregate([.. tier.Products], eligible);
        IReadOnlyList<TierProductEvaluation> products =
            TierProductConditionEvaluator.Evaluate([.. tier.Products], purchases);
        TierPurchaseMetrics metrics = TierPurchaseMetricsCalculator.Measure(
            products,
            purchases,
            cartonConditionActive: true);
        if (!metrics.PackagingValid)
        {
            return VolumeTierMetric.Invalid("InvalidPackaging");
        }

        return VolumeTierMetric.From(metrics);
    }
}

public readonly record struct VolumeTierMetric(
    bool IsValid,
    string? ReasonCode,
    long UnitQuantity,
    long AmountMinorUnits,
    BigInteger CartonNumerator,
    BigInteger CartonDenominator)
{
    public static VolumeTierMetric Invalid(string reason) =>
        new(false, reason, 0, 0, BigInteger.Zero, BigInteger.One);

    public static VolumeTierMetric From(TierPurchaseMetrics metrics) =>
        new(
            metrics.PackagingValid,
            metrics.PackagingValid ? null : "InvalidPackaging",
            metrics.TotalQuantity,
            metrics.TotalAmount,
            metrics.CartonNumerator,
            metrics.CartonDenominator);

    public decimal DisplayValue => UnitQuantity;

    public int CompareTo(decimal bound) =>
        PositiveFractionMath.Compare(CartonNumerator, CartonDenominator, bound);
}
