using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartPriceRefs
{
    public static CartPriceRef FromListed(
        Guid priceId,
        long listedMinorUnits,
        decimal taxPercent = 0m,
        decimal discountPercent = 0m,
        decimal maxMarginPercent = 0m)
    {
        CartDisplayPrices prices = CartDisplayPricing.Compute(listedMinorUnits, taxPercent, discountPercent);
        decimal current = CartMarginPercents.Current(listedMinorUnits, prices.FinalPrice);
        decimal max = CartMarginPercents.Max(
            maxMarginPercent > 0 ? maxMarginPercent : discountPercent,
            current);
        return new CartPriceRef(
            priceId,
            listedMinorUnits,
            prices.BasePrice,
            prices.DiscountPrice,
            prices.FinalPrice,
            max,
            current,
            prices.FinalPrice);
    }

    public static CartPriceRef FromLineDiscount(
        Guid priceId,
        long listedMinorUnits,
        int quantity,
        decimal taxPercent,
        decimal lineDiscountAmount,
        decimal maxMarginPercent = 0m)
    {
        CartDisplayPrices line = CartDisplayPricing.ComputeLine(
            listedMinorUnits,
            quantity,
            taxPercent,
            lineDiscountAmount);
        CartDisplayPrices unit = CartDisplayPricing.ToUnit(line, quantity);
        decimal current = CartMarginPercents.Current(listedMinorUnits, unit.FinalPrice);
        decimal max = CartMarginPercents.Max(maxMarginPercent, current);
        return new CartPriceRef(
            priceId,
            listedMinorUnits,
            unit.BasePrice,
            unit.DiscountPrice,
            unit.FinalPrice,
            max,
            current,
            line.FinalPrice);
    }
}
