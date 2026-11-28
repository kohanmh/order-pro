using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartDisplayTotals
{
    public static CartDisplayPrices Sum(IEnumerable<CartItemResponse> items) =>
        SumLines(items.Select(item =>
        {
            int quantity = item.Quantity > 0 ? item.Quantity : 0;
            if (quantity <= 0)
            {
                return new CartDisplayPrices(0m, 0m, 0m, 0m);
            }

            // Reconstruct line from unit display fields (set by ComputeLine → ToUnit).
            return new CartDisplayPrices(
                (decimal)item.Price.Price * quantity,
                item.Price.BasePrice * quantity,
                item.Price.DiscountPrice * quantity,
                item.Price.FinalPrice * quantity);
        }));

    public static CartDisplayPrices SumLines(IEnumerable<CartDisplayPrices> lines)
    {
        decimal price = 0m;
        decimal basePrice = 0m;
        decimal discountPrice = 0m;
        decimal finalPrice = 0m;
        foreach (CartDisplayPrices line in lines)
        {
            price += line.Price;
            basePrice += line.BasePrice;
            discountPrice += line.DiscountPrice;
            finalPrice += line.FinalPrice;
        }

        return new CartDisplayPrices(
            decimal.Round(price, 2, MidpointRounding.AwayFromZero),
            decimal.Round(basePrice, 2, MidpointRounding.AwayFromZero),
            decimal.Round(discountPrice, 2, MidpointRounding.AwayFromZero),
            decimal.Round(finalPrice, 2, MidpointRounding.AwayFromZero));
    }
}
