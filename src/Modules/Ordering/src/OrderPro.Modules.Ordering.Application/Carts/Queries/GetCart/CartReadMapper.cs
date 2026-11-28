using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

internal static class CartReadMapper
{
    public static CartResponse Map(
        CartReadRow cart,
        IEnumerable<CartItemReadRow> items,
        bool replayed,
        IReadOnlyDictionary<Guid, CatalogProductLookupItem>? products = null,
        IReadOnlyDictionary<Guid, VendorBranchLookupItem>? branches = null)
    {
        CartLineDraft[] ordered = items
            .OrderBy(x => x.Id)
            .Select(item => MapDraft(item, products, branches))
            .ToArray();
        return CartResponseFactory.Assemble(
            cart.Id,
            cart.CustomerId,
            cart.StoreId,
            cart.CouponCodes,
            Convert.ToBase64String(cart.RowVersion),
            replayed,
            ordered);
    }

    public static CartLineDraft MapDraft(
        CartItemReadRow item,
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
        CartItemReadRow item,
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
            checked(item.UnitPriceMinorUnits * item.Quantity),
            item.Currency,
            item.PricedAtUtc,
            item.PriceValidFromUtc,
            item.PriceValidUntilUtc,
            Convert.ToBase64String(item.RowVersion));
}
