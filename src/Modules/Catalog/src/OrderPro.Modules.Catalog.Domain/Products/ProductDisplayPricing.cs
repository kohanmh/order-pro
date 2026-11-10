using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Domain.Products;

public static class ProductDisplayPricing
{
    public static ProductDisplayPrices Compute(decimal listedPrice, decimal taxPercent, decimal discountPercent)
    {
        TaxInclusiveBreakdown prices = TaxInclusiveMoney.Compute(listedPrice, taxPercent, discountPercent);
        return new ProductDisplayPrices(prices.Gross, prices.Net, prices.DiscountedNet, prices.Final);
    }
}
