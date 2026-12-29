using OrderPro.BuildingBlocks.Domain;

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
        return CommercialMoney.SettlementNet(grossMinorUnits, taxPercent);
    }

    /// <summary>
    /// Inverse of <see cref="NetMinorUnits"/> for suggestion display amounts.
    /// </summary>
    public static long GrossMinorUnits(long netMinorUnits, decimal taxPercent)
    {
        return CommercialMoney.SettlementGross(netMinorUnits, taxPercent);
    }
}
