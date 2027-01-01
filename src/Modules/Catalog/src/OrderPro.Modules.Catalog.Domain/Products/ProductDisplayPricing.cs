
using OrderPro.BuildingBlocks.Domain;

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
        CommercialDisplayPrices prices = CommercialMoney.DisplayUnit(listedPrice, taxPercent, discountPercent);
        return new ProductDisplayPrices(prices.Price, prices.BasePrice, prices.DiscountPrice, prices.FinalPrice);
    }
}
