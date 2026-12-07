using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetPromotionCart;

internal static class PromotionCartDiscounts
{
    public static PromotionCartAppliedDiscount[] FromItems(
        IReadOnlyList<CartItemResponse> items) =>
    [
        .. items.SelectMany(item => item.AppliedDiscounts ?? [])
            .Where(discount => discount.AmountMinorUnits > 0)
            .GroupBy(discount => discount.DiscountId)
            .Select(group => new PromotionCartAppliedDiscount(
                group.Key,
                checked(group.Sum(discount => discount.AmountMinorUnits))))
    ];
}
