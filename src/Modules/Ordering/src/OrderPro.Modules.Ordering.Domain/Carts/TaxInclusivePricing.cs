namespace OrderPro.Modules.Ordering.Domain.Carts;

/// <summary>
/// When a product tax rate is active, Catalog list / cart unit prices are tax-inclusive.
/// Checkout, cart settlement, and Engagement strip tax to whole rials (0dp) per unit,
/// then multiply by quantity — matching order / invoice payable math.
/// </summary>
public static class TaxInclusivePricing
{
    public static long NetMinorUnits(long grossMinorUnits, decimal taxPercent)
    {
        if (grossMinorUnits <= 0 || taxPercent <= 0)
        {
            return grossMinorUnits;
        }

        return (long)decimal.Round(
            grossMinorUnits * 100m / (100m + taxPercent),
            0,
            MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Inverse of <see cref="NetMinorUnits"/> for suggestion display amounts.
    /// </summary>
    public static long GrossMinorUnits(long netMinorUnits, decimal taxPercent)
    {
        if (netMinorUnits <= 0 || taxPercent <= 0)
        {
            return netMinorUnits;
        }

        return (long)decimal.Round(
            netMinorUnits * (100m + taxPercent) / 100m,
            0,
            MidpointRounding.AwayFromZero);
    }
}
