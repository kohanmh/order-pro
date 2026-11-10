using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Carts;

/// <summary>
/// When a product tax rate is active, Catalog list / cart unit prices are tax-inclusive.
/// Discount engines and checkout tax expect the exclusive (net) base: strip tax first,
/// apply discount (including ceiling), then add tax on the discounted base.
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

    public static long PayableTaxMinorUnits(
        long grossUnitMinorUnits,
        int quantity,
        decimal taxPercent,
        long discountMinorUnits)
    {
        int qty = quantity > 0 ? quantity : 1;
        long netSubtotal = checked(NetMinorUnits(grossUnitMinorUnits, taxPercent) * qty);
        long discount = discountMinorUnits < 0 ? 0 : discountMinorUnits;
        if (discount > netSubtotal)
        {
            discount = netSubtotal;
        }

        TaxInclusiveBreakdown payable = TaxInclusiveMoney.FromAbsoluteDiscount(
            grossUnitMinorUnits * qty,
            taxPercent,
            discount);
        long tax = payable.FinalMinorUnits - (netSubtotal - discount);
        return tax < 0 ? 0 : tax;
    }
}
