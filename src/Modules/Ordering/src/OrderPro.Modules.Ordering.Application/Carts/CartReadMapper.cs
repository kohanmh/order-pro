namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartReadMapper
{
    public static CartResponse Map(CartReadRow cart, IEnumerable<CartItemResponse> items, bool replayed)
    {
        CartItemResponse[] ordered = items.OrderBy(x => x.Id).ToArray();
        return CartResponseFactory.Assemble(
            cart.Id,
            cart.CustomerId,
            cart.StoreId,
            cart.CouponCodes,
            Convert.ToBase64String(cart.RowVersion),
            replayed,
            ordered);
    }

    public static CartItemResponse MapItem(CartItemReadRow item) =>
        new(
            item.Id,
            item.ProductId,
            item.VendorProductId,
            item.VendorId,
            item.VendorBranchId,
            item.PriceId,
            item.Quantity,
            item.ProductMinimumQuantity,
            item.ProductMaximumQuantity,
            item.PackSize,
            item.OfferMinimumQuantity,
            item.UnitPriceMinorUnits,
            checked(item.UnitPriceMinorUnits * item.Quantity),
            item.Currency,
            item.PricedAtUtc,
            item.PriceValidFromUtc,
            item.PriceValidUntilUtc,
            Convert.ToBase64String(item.RowVersion));
}
