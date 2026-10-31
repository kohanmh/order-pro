using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartPriceRefs
{
    public static CartPriceRef FromListed(
        Guid priceId,
        long listedMinorUnits,
        decimal taxPercent = 0m,
        decimal discountPercent = 0m)
    {
        CartDisplayPrices prices = CartDisplayPricing.Compute(listedMinorUnits, taxPercent, discountPercent);
        return new CartPriceRef(
            priceId,
            listedMinorUnits,
            prices.BasePrice,
            prices.DiscountPrice,
            prices.FinalPrice);
    }
}
