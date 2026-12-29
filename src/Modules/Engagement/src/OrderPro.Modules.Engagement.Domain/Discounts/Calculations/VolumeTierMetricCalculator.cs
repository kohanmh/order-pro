using System.Numerics;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

/// <summary>Exact per-tier metric. Carton shares stay unrounded until display.</summary>
public static class VolumeTierMetricCalculator
{
    public static VolumeTierMetric Measure(
        DiscountTier tier,
        IReadOnlyList<DiscountLine> eligible)
    {
        if (eligible.Count == 0)
        {
            return VolumeTierMetric.Empty(tier.CalculationBasis);
        }

        return tier.CalculationBasis switch
        {
            VolumeCalculationBasis.Carton => MeasureCarton(eligible),
            VolumeCalculationBasis.Amount => VolumeTierMetric.Amount(eligible.Sum(line => line.TotalMinorUnits)),
            VolumeCalculationBasis.None => VolumeTierMetric.Units(eligible.Sum(line => (long)line.Quantity)),
            _ => VolumeTierMetric.Units(eligible.Sum(line => (long)line.Quantity))
        };
    }

    private static VolumeTierMetric MeasureCarton(IReadOnlyList<DiscountLine> eligible)
    {
        if (eligible.Any(line => line.PiecesPerCarton <= 0))
        {
            return VolumeTierMetric.Invalid(VolumeCalculationBasis.Carton, "InvalidPackaging");
        }

        (BigInteger numerator, BigInteger denominator) =
            PositiveFractionMath.Sum(eligible.Select(line => (line.Quantity, line.PiecesPerCarton)));
        return VolumeTierMetric.Carton(numerator, denominator);
    }
}

public readonly record struct VolumeTierMetric(
    VolumeCalculationBasis Basis,
    bool IsValid,
    string? ReasonCode,
    long UnitQuantity,
    long AmountMinorUnits,
    BigInteger CartonNumerator,
    BigInteger CartonDenominator)
{
    public static VolumeTierMetric Empty(VolumeCalculationBasis basis) =>
        new(basis, true, null, 0, 0, BigInteger.Zero, BigInteger.One);

    public static VolumeTierMetric Invalid(VolumeCalculationBasis basis, string reason) =>
        new(basis, false, reason, 0, 0, BigInteger.Zero, BigInteger.One);

    public static VolumeTierMetric Units(long quantity) =>
        new(VolumeCalculationBasis.Unit, true, null, quantity, 0, BigInteger.Zero, BigInteger.One);

    public static VolumeTierMetric Amount(long amountMinorUnits) =>
        new(VolumeCalculationBasis.Amount, true, null, 0, amountMinorUnits, BigInteger.Zero, BigInteger.One);

    public static VolumeTierMetric Carton(BigInteger numerator, BigInteger denominator) =>
        new(VolumeCalculationBasis.Carton, denominator > 0, denominator > 0 ? null : "InvalidPackaging", 0, 0, numerator, denominator);

    public decimal DisplayValue => Basis switch
    {
        VolumeCalculationBasis.Carton when CartonDenominator > 0 =>
            PositiveFractionMath.ToDisplayDecimal(CartonNumerator, CartonDenominator, 1_000_000),
        VolumeCalculationBasis.Amount => AmountMinorUnits,
        _ => UnitQuantity
    };

    public int CompareTo(decimal bound) => Basis switch
    {
        VolumeCalculationBasis.Carton when CartonDenominator > 0 =>
            PositiveFractionMath.Compare(CartonNumerator, CartonDenominator, bound),
        VolumeCalculationBasis.Amount => ((decimal)AmountMinorUnits).CompareTo(bound),
        _ => ((decimal)UnitQuantity).CompareTo(bound)
    };

    public decimal RemainingTo(decimal minimum)
    {
        if (!IsValid)
        {
            return minimum;
        }

        int compared = CompareTo(minimum);
        if (compared >= 0)
        {
            return 0;
        }

        return Basis switch
        {
            VolumeCalculationBasis.Carton => minimum - DisplayValue,
            VolumeCalculationBasis.Amount => minimum - AmountMinorUnits,
            _ => minimum - UnitQuantity
        };
    }
}
