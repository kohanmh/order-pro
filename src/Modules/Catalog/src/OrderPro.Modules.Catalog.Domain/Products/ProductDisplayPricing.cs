using OrderPro.Modules.Catalog.Domain.TaxRates;

namespace OrderPro.Modules.Catalog.Domain.Products;

public static class ProductDisplayPricing
{
    public static ProductDisplayPrices Compute(decimal listedPrice, decimal taxPercent, decimal discountPercent)
    {
        decimal tax = taxPercent > 0 ? taxPercent : 0m;
        decimal discount = discountPercent < 0 ? 0m : Math.Min(100m, discountPercent);
        decimal price = listedPrice < 0 ? 0m : listedPrice;
        decimal basePrice = tax <= 0
            ? price
            : decimal.Round(100m * price / (100m + tax), 2, MidpointRounding.AwayFromZero);
        decimal discountPrice = decimal.Round(
            basePrice - discount * basePrice / 100m,
            2,
            MidpointRounding.AwayFromZero);
        decimal finalPrice = discountPrice + TaxPolicy.CalculateLineTax(discountPrice, tax);
        return new ProductDisplayPrices(price, basePrice, discountPrice, finalPrice);
    }
}
