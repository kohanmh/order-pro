using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Domain.TaxRates;

namespace OrderPro.Modules.Catalog.Domain.Products;

/// <summary>
/// Canonical storefront unit pricing (shared contract with Pricing/Ordering display):
/// tax-inclusive list → exclusive net (2dp) → discount on net (2dp) → add tax (2dp).
/// With no discount, <see cref="ProductDisplayPrices.FinalPrice"/> equals the listed price
/// so strip/re-apply never invents drift (e.g. 1,170,000 @ 7% stays 1,170,000.00).
/// </summary>
public static class ProductDisplayPricing
{
    public static ProductDisplayPrices Compute(decimal listedPrice, decimal taxPercent, decimal discountPercent)
    {
        decimal tax = taxPercent > 0 ? taxPercent : 0m;
        decimal discount = discountPercent < 0 ? 0m : Math.Min(100m, discountPercent);
        decimal price = listedPrice < 0 ? 0m : listedPrice;
        decimal basePrice = TaxPolicy.NetFromGross(price, tax);
        if (discount == 0m)
        {
            // Round-trip: tax-inclusive list must survive strip → re-tax unchanged.
            return new ProductDisplayPrices(price, basePrice, basePrice, price);
        }

        decimal discountPrice = decimal.Round(
            basePrice - discount * basePrice / 100m,
            2,
            MidpointRounding.AwayFromZero);
        if (discountPrice < 0m)
        {
            discountPrice = 0m;
        }

        decimal finalPrice = discountPrice + TaxPolicy.CalculateLineTax(discountPrice, tax);
        return new ProductDisplayPrices(price, basePrice, discountPrice, finalPrice);
    }
}
