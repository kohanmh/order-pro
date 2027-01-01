using Microsoft.Extensions.Logging;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Pricing.PublicApi;
using CatalogProductLookupItem = OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartPricedResponse
{
    public static async Task<CartResponse> BuildAsync(
        Cart cart,
        bool replayed,
        ICatalogQueryApi catalog,
        IPricingQueryApi pricing,
        ICustomerStoreAccessApi customers,
        IEngagementPricingApi engagement,
        Guid actorUserId,
        string bearer,
        CancellationToken cancellationToken,
        ILogger? logger = null,
        IReadOnlyDictionary<Guid, CatalogDiscountFacts>? knownFacts = null)
    {
        CartItem[] items = [.. cart.Items];
        CartResponse fallback = CartResponseFactory.Create(cart, items, replayed);
        if (items.Length == 0)
        {
            return fallback with { PricingComplete = true };
        }

        if (string.IsNullOrWhiteSpace(bearer))
        {
            return fallback;
        }

        try
        {
            (IReadOnlyDictionary<Guid, CatalogProductLookupItem> products,
                IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches) = await CartLookups.LoadAsync(
                catalog,
                pricing,
                items.Select(item => item.ProductId),
                items.Select(item => item.VendorBranchId ?? Guid.Empty),
                cancellationToken);
            CartResponse snapshot = CartResponseFactory.Create(cart, items, replayed, products, branches);
            return await CartDisplayPriceApplier.ApplyCartAsync(
                snapshot,
                catalog,
                customers,
                engagement,
                actorUserId,
                bearer,
                cancellationToken,
                knownFacts);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger?.LogWarning(exception, "Cart {CartId} was saved but display pricing is incomplete", cart.Id);
            return fallback;
        }
    }
}