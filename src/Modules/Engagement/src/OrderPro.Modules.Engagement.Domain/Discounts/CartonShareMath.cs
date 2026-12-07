namespace OrderPro.Modules.Engagement.Domain.Discounts;

/// <summary>
/// Exact carton-share arithmetic for multi-product volume schemes.
/// Each product contributes quantity÷piecesPerCarton as a rational; sums are
/// reduced by GCD so 4/12+10/15 compares equal to 1 without display rounding.
/// </summary>
public static class CartonShareMath
{
    public static void Add(ref Int128 numerator, ref Int128 denominator, int quantity, int piecesPerCarton)
    {
        if (piecesPerCarton <= 0 || quantity <= 0 || denominator <= 0)
        {
            return;
        }

        Int128 qty = quantity;
        Int128 pack = piecesPerCarton;
        numerator = numerator * pack + qty * denominator;
        denominator *= pack;
        Reduce(ref numerator, ref denominator);
    }

    public static (Int128 Numerator, Int128 Denominator) Sum(
        IEnumerable<(int Quantity, int PiecesPerCarton)> parts)
    {
        Int128 numerator = 0;
        Int128 denominator = 1;
        foreach ((int quantity, int piecesPerCarton) in parts)
        {
            Add(ref numerator, ref denominator, quantity, piecesPerCarton);
        }

        return (numerator, denominator);
    }

    public static int Compare(Int128 numerator, Int128 denominator, decimal bound)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(denominator);

        if (bound == 0m)
        {
            return numerator == 0 ? 0 : 1;
        }

        // bound = B / 10^S with S <= 6 (tier column scale). Compare N/D ? B/10^S
        // as N * 10^S ? B * D without converting the share itself to a rounded decimal.
        const int Scale = 1_000_000;
        var boundScaled = (Int128)decimal.Truncate(decimal.Round(bound * Scale, 0, MidpointRounding.AwayFromZero));
        Int128 left = numerator * Scale;
        Int128 right = boundScaled * denominator;
        return left.CompareTo(right);
    }

    /// <summary>
    /// Smallest non-negative piece count for one product that lifts
    /// (otherShare + qty/pack) to at least <paramref name="minimumCartons"/>.
    /// </summary>
    public static int? PiecesToReachMinimum(
        Int128 otherNumerator,
        Int128 otherDenominator,
        decimal minimumCartons,
        int piecesPerCarton)
    {
        if (piecesPerCarton <= 0 || otherDenominator <= 0 || minimumCartons <= 0)
        {
            return minimumCartons <= 0 ? 0 : null;
        }

        if (Compare(otherNumerator, otherDenominator, minimumCartons) >= 0)
        {
            return 0;
        }

        const int Scale = 1_000_000;
        var minScaled = (Int128)decimal.Truncate(
            decimal.Round(minimumCartons * Scale, 0, MidpointRounding.AwayFromZero));
        // need qty such that (oN/oD + qty/P) >= min
        // (oN*P + qty*oD) / (oD*P) >= min
        // oN*P + qty*oD >= min * oD * P
        // qty*oD >= min*oD*P - oN*P
        // qty >= ceil( P * (min*oD - oN) / oD )
        Int128 deficit = minScaled * otherDenominator - otherNumerator * Scale;
        if (deficit <= 0)
        {
            return 0;
        }

        Int128 numerator = deficit * piecesPerCarton;
        Int128 denominator = otherDenominator * Scale;
        Int128 pieces = (numerator + denominator - 1) / denominator;
        if (pieces <= 0)
        {
            return 0;
        }

        return pieces > int.MaxValue ? null : (int)pieces;
    }

    public static decimal ToDisplayDecimal(Int128 numerator, Int128 denominator, int decimals = 2)
    {
        if (denominator <= 0)
        {
            return 0m;
        }

        decimal value = (decimal)numerator / (decimal)denominator;
        return decimal.Round(value, decimals, MidpointRounding.AwayFromZero);
    }

    private static void Reduce(ref Int128 numerator, ref Int128 denominator)
    {
        Int128 gcd = Gcd(Abs(numerator), Abs(denominator));
        if (gcd > 1)
        {
            numerator /= gcd;
            denominator /= gcd;
        }
    }

    private static Int128 Gcd(Int128 left, Int128 right)
    {
        while (right != 0)
        {
            Int128 remainder = left % right;
            left = right;
            right = remainder;
        }

        return left;
    }

    private static Int128 Abs(Int128 value) => value < 0 ? -value : value;
}
