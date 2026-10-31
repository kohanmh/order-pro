namespace OrderPro.Modules.Ordering.Domain.Carts;

public sealed record CartDisplayPrices(decimal Price, decimal BasePrice, decimal DiscountPrice, decimal FinalPrice);

public static class CartDisplayPricing
{
    public static CartDisplayPrices Compute(decimal listedPrice, decimal taxPercent, decimal discountPercent)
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
        decimal lineTax = discountPrice <= 0 || tax <= 0
            ? 0m
            : decimal.Round(discountPrice * tax / 100m, 2, MidpointRounding.AwayFromZero);
        decimal finalPrice = discountPrice + lineTax;
        return new CartDisplayPrices(price, basePrice, discountPrice, finalPrice);
    }
}
