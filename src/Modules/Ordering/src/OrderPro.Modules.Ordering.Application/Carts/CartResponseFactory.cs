using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartResponseFactory
{
    public static CartResponse Create(Cart cart, IReadOnlyList<CartItem> items, bool replayed)
    {
        CartItem[] ordered = items.OrderBy(x => x.Id).ToArray();
        IReadOnlyList<CartItemResponse> mapped = ordered.Select(MapItem).ToArray();
        return Assemble(
            cart.Id,
            cart.CustomerId,
            cart.StoreId,
            cart.CouponCodes,
            RowVersionParser.ToBase64(cart.RowVersion),
            replayed,
            mapped);
    }

    public static async Task<Result<CartResponse>> LoadOwnedAsync(
        ICartRepository carts,
        Guid userId,
        Guid cartId,
        bool replayed,
        CancellationToken cancellationToken)
    {
        Cart? cart = await carts.GetOwnedAsync(userId, cartId, cancellationToken);
        if (cart is null)
        {
            return Result.Failure<CartResponse>(CartErrors.NotFound(cartId));
        }

        IReadOnlyList<CartItem> items = cart.Items.Count > 0
            ? cart.Items.ToArray()
            : await carts.ListItemsAsync(cartId, cancellationToken);

        return Create(cart, items, replayed);
    }

    internal static CartResponse Assemble(
        Guid id,
        Guid customerId,
        Guid? storeId,
        string couponCodes,
        string rowVersion,
        bool replayed,
        IReadOnlyList<CartItemResponse> items,
        long discountMinorUnits = 0,
        long taxMinorUnits = 0,
        string nextDiscountHint = "")
    {
        CartItemResponse[] ordered = items.OrderBy(x => x.Id).ToArray();
        string[] currencies = ordered.Select(x => x.Currency).Distinct(StringComparer.Ordinal).ToArray();
        long subtotal = ordered.Sum(x => x.TotalMinorUnits);
        long payable = checked(subtotal - discountMinorUnits + taxMinorUnits);
        CartBranchGroupResponse[] groups = ordered
            .GroupBy(x => (x.VendorId, Branch: x.VendorBranchId ?? Guid.Empty))
            .Select(group =>
            {
                long groupSubtotal = group.Sum(x => x.TotalMinorUnits);
                return new CartBranchGroupResponse(
                    group.Key.VendorId,
                    group.Key.Branch,
                    groupSubtotal,
                    0,
                    0,
                    groupSubtotal);
            })
            .ToArray();

        return new CartResponse(
            id,
            customerId,
            storeId,
            couponCodes.Split(',', StringSplitOptions.RemoveEmptyEntries),
            subtotal,
            discountMinorUnits,
            payable,
            currencies.Length == 1 ? currencies[0] : string.Empty,
            rowVersion,
            replayed,
            ordered,
            taxMinorUnits,
            discountMinorUnits,
            nextDiscountHint,
            groups);
    }

    public static CartItemResponse MapItem(CartItem item) =>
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
            item.TotalMinorUnits,
            item.Currency,
            item.PricedAtUtc,
            item.PriceValidFromUtc,
            item.PriceValidUntilUtc,
            RowVersionParser.ToBase64(item.RowVersion));
}
