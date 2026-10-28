using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class ProductCardPricing
{
    public static ProductCardResponse WithListedPrice(
        ProductCardResponse card,
        decimal listedPrice,
        decimal discountPercent = 0m)
    {
        ProductDisplayPrices prices = ProductDisplayPricing.Compute(listedPrice, card.TaxPercent, discountPercent);
        return card with
        {
            Price = prices.Price,
            BasePrice = prices.BasePrice,
            DiscountPrice = prices.DiscountPrice,
            FinalPrice = prices.FinalPrice,
            PackPrice = prices.BasePrice * card.PackSize,
            DiscountPercent = discountPercent,
            DiscountedPrice = prices.FinalPrice,
            DiscountedPackPrice = prices.FinalPrice * card.PackSize
        };
    }
}
