using System.Numerics;

namespace OrderPro.BuildingBlocks.Domain;

/// <summary>Integer arithmetic for sums and comparisons of non-negative fractions.</summary>
public static class PositiveFractionMath
{
    public static void Add(ref BigInteger numerator, ref BigInteger denominator, int units, int unitsPerWhole)
    {
        if (units <= 0 || unitsPerWhole <= 0)
        {
            return;
        }

        var sharedFactor = BigInteger.GreatestCommonDivisor(denominator, unitsPerWhole);
        BigInteger multiplier = unitsPerWhole / sharedFactor;
        numerator = numerator * multiplier + units * (denominator / sharedFactor);
        denominator *= multiplier;

        var commonFactor = BigInteger.GreatestCommonDivisor(numerator, denominator);
        numerator /= commonFactor;
        denominator /= commonFactor;
    }

    public static (BigInteger Numerator, BigInteger Denominator) Sum(
        IEnumerable<(int Units, int UnitsPerWhole)> parts)
    {
        BigInteger numerator = BigInteger.Zero;
        BigInteger denominator = BigInteger.One;
        foreach ((int units, int unitsPerWhole) in parts)
        {
            Add(ref numerator, ref denominator, units, unitsPerWhole);
        }

        return (numerator, denominator);
    }

    public static int Compare(BigInteger numerator, BigInteger denominator, decimal bound)
    {
        (BigInteger boundNumerator, BigInteger boundDenominator) = FromDecimal(bound);
        return (numerator * boundDenominator).CompareTo(boundNumerator * denominator);
    }

    public static int? UnitsToReachMinimum(
        BigInteger numerator,
        BigInteger denominator,
        decimal minimum,
        int unitsPerWhole)
    {
        if (unitsPerWhole <= 0)
        {
            return null;
        }

        (BigInteger boundNumerator, BigInteger boundDenominator) = FromDecimal(minimum);
        BigInteger deficit = boundNumerator * denominator - numerator * boundDenominator;
        if (deficit <= 0)
        {
            return 0;
        }

        BigInteger divisor = denominator * boundDenominator;
        var units = BigInteger.DivRem(deficit * unitsPerWhole, divisor, out BigInteger remainder);
        if (!remainder.IsZero)
        {
            units += BigInteger.One;
        }

        return units > int.MaxValue ? null : (int)units;
    }

    public static BigInteger RoundScaled(BigInteger numerator, BigInteger denominator, int scale)
    {
        var rounded = BigInteger.DivRem(numerator * scale, denominator, out BigInteger remainder);
        return remainder * 2 >= denominator ? rounded + BigInteger.One : rounded;
    }

    public static decimal ToDisplayDecimal(BigInteger numerator, BigInteger denominator, int scale) =>
        (decimal)RoundScaled(numerator, denominator, scale) / scale;

    public static (BigInteger Numerator, BigInteger Denominator) FromDecimal(decimal value)
    {
        Span<int> bits = stackalloc int[4];
        _ = decimal.GetBits(value, bits);
        BigInteger numerator = ((BigInteger)unchecked((uint)bits[2]) << 64)
            | ((BigInteger)unchecked((uint)bits[1]) << 32)
            | unchecked((uint)bits[0]);
        int scale = (bits[3] >> 16) & 0xFF;
        return (bits[3] < 0 ? -numerator : numerator, BigInteger.Pow(10, scale));
    }
}
