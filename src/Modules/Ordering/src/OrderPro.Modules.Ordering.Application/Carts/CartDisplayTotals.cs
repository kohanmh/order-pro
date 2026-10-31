using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartDisplayTotals
{
    public static CartDisplayPrices Sum(IEnumerable<CartItemResponse> items)
    {
        decimal price = 0m;
        decimal basePrice = 0m;
        decimal discountPrice = 0m;
        decimal finalPrice = 0m;
        foreach (CartItemResponse item in items)
        {
            int quantity = item.Quantity > 0 ? item.Quantity : 0;
            price += (decimal)item.Price.Price * quantity;
            basePrice += item.Price.BasePrice * quantity;
            discountPrice += item.Price.DiscountPrice * quantity;
            finalPrice += item.Price.FinalPrice * quantity;
        }

        return new CartDisplayPrices(
            price,
            decimal.Round(basePrice, 2, MidpointRounding.AwayFromZero),
            decimal.Round(discountPrice, 2, MidpointRounding.AwayFromZero),
            decimal.Round(finalPrice, 2, MidpointRounding.AwayFromZero));
    }
}
