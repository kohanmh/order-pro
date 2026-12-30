using System.Numerics;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record TierPurchaseMetrics(
    long TotalQuantity,
    long TotalAmount,
    BigInteger CartonNumerator,
    BigInteger CartonDenominator,
    int DistinctProductCount,
    bool PackagingValid,
    decimal DisplayCartons);

public static class TierPurchaseMetricsCalculator
{
    public static TierPurchaseMetrics Measure(
        IReadOnlyList<TierProductEvaluation> evaluations,
        IReadOnlyDictionary<Guid, AggregatedTierProduct> purchases,
        bool cartonConditionActive)
    {
        long quantity = 0;
        long amount = 0;
        BigInteger numerator = BigInteger.Zero;
        BigInteger denominator = BigInteger.One;
        int distinct = 0;
        bool packagingValid = true;

        foreach (TierProductEvaluation evaluation in evaluations)
        {
            if (evaluation.Status != TierProductStatus.Qualified
                || !purchases.TryGetValue(evaluation.ProductId, out AggregatedTierProduct? purchase))
            {
                continue;
            }

            distinct++;
            quantity = checked(quantity + purchase.ActualQuantity);
            foreach (DiscountLine line in purchase.Lines)
            {
                amount = checked(amount + line.TotalMinorUnits);
            }

            if (!cartonConditionActive)
            {
                continue;
            }

            if (purchase.PiecesPerCarton <= 0 || purchase.ActualQuantity > int.MaxValue)
            {
                packagingValid = false;
                continue;
            }

            PositiveFractionMath.Add(
                ref numerator,
                ref denominator,
                (int)purchase.ActualQuantity,
                purchase.PiecesPerCarton);
        }

        decimal display = packagingValid && denominator > 0
            ? PositiveFractionMath.ToDisplayDecimal(numerator, denominator, 1_000_000)
            : 0;
        return new TierPurchaseMetrics(
            quantity,
            amount,
            numerator,
            denominator,
            distinct,
            packagingValid,
            display);
    }
}
