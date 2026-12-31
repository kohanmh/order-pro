using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

internal static class CartResponseFactory
{
    public static CartResponse Create(
        Cart cart,
        IReadOnlyList<CartItem> items,
        bool replayed,
        IReadOnlyDictionary<Guid, CatalogProductLookupItem>? products = null,
        IReadOnlyDictionary<Guid, VendorBranchLookupItem>? branches = null)
    {
        CartItem[] ordered = items.OrderBy(x => x.Id).ToArray();
        IReadOnlyList<CartLineDraft> mapped = ordered.Select(item => MapDraft(item, products, branches)).ToArray();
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
        ICartCommandRepository carts,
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
        IReadOnlyList<CartLineDraft> items,
        long discountMinorUnits = 0,
        long taxMinorUnits = 0,
        string nextDiscountHint = "")
    {
        CartLineDraft[] ordered = items.OrderBy(x => x.Item.Id).ToArray();
        string[] currencies = ordered.Select(x => x.Item.Currency).Distinct(StringComparer.Ordinal).ToArray();
        long subtotal = ordered.Sum(x => x.Item.TotalMinorUnits);
        long payable = checked(subtotal - discountMinorUnits + taxMinorUnits);
        CartVendorBranchResponse[] vendorBranches = ordered
            .GroupBy(x => (x.VendorId, x.VendorBranchId))
            .Select(group =>
            {
                CartItemResponse[] groupItems = [.. group.Select(x => x.Item)];
                long groupSubtotal = groupItems.Sum(x => x.TotalMinorUnits);
                CartLineDraft first = group.First();
                CartDisplayPrices groupPrices = CartDisplayTotals.Sum(groupItems);
                return new CartVendorBranchResponse(
                    group.Key.VendorId,
                    first.VendorName,
                    group.Key.VendorBranchId,
                    first.VendorBranchName,
                    groupItems,
                    groupSubtotal,
                    0,
                    0,
                    groupSubtotal,
                    groupPrices.Price,
                    groupPrices.BasePrice,
                    groupPrices.DiscountPrice,
                    groupPrices.FinalPrice);
            })
            .ToArray();

        CartDisplayPrices cartPrices = CartDisplayTotals.Sum(ordered.Select(x => x.Item));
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
            vendorBranches,
            taxMinorUnits,
            discountMinorUnits,
            nextDiscountHint,
            cartPrices.Price,
            cartPrices.BasePrice,
            cartPrices.DiscountPrice,
            cartPrices.FinalPrice);
    }

    public static CartLineDraft MapDraft(
        CartItem item,
        IReadOnlyDictionary<Guid, CatalogProductLookupItem>? products = null,
        IReadOnlyDictionary<Guid, VendorBranchLookupItem>? branches = null)
    {
        string productName = string.Empty;
        string productUnit = string.Empty;
        string productDisplayUnit = string.Empty;
        if (products is not null
            && products.TryGetValue(item.ProductId, out CatalogProductLookupItem? product))
        {
            productName = product.Name;
            productUnit = product.Unit ?? string.Empty;
            productDisplayUnit = string.IsNullOrWhiteSpace(product.DisplayUnit)
                ? productUnit
                : product.DisplayUnit;
        }

        Guid branchId = item.VendorBranchId ?? Guid.Empty;
        string vendorName = string.Empty;
        string vendorBranchName = string.Empty;
        Guid vendorId = item.VendorId;
        if (branches is not null && branches.TryGetValue(branchId, out VendorBranchLookupItem? branch))
        {
            vendorName = branch.VendorName;
            vendorBranchName = branch.Name;
            if (vendorId == Guid.Empty)
            {
                vendorId = branch.VendorId;
            }
        }

        return new CartLineDraft(
            MapItem(item, productName, productUnit, productDisplayUnit),
            vendorId,
            vendorName,
            branchId,
            vendorBranchName);
    }

    public static CartItemResponse MapItem(
        CartItem item,
        string productName = "",
        string productUnit = "",
        string productDisplayUnit = "") =>
        new(
            item.Id,
            new CartProductRef(item.ProductId, productName, productUnit, productDisplayUnit),
            item.VendorProductId,
            CartPriceRefs.FromListed(item.PriceId, item.UnitPriceMinorUnits),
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

internal sealed record CartLineDraft(
    CartItemResponse Item,
    Guid VendorId,
    string VendorName,
    Guid VendorBranchId,
    string VendorBranchName);
