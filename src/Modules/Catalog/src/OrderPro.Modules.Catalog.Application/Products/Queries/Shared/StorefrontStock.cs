using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class StorefrontStock
{
    public static async Task<Result<IReadOnlyList<ProductCardResponse>>> ApplyAsync(
        IInventoryAvailabilityApi inventory,
        Guid storeId,
        IReadOnlyList<ProductCardResponse> cards,
        CancellationToken cancellationToken)
    {
        InventoryBranchProductScope[] scopes =
        [
            .. cards.Where(HasStoreOffer)
                .Select(card => (Card: card, Required: RequiredQuantity(card)))
                .Where(item => item.Card.MaxOrderQuantity <= 0 || item.Required <= item.Card.MaxOrderQuantity)
                .GroupBy(item => item.Card.ListedVendorBranchId.GetValueOrDefault())
                .Select(group => new InventoryBranchProductScope(group.Key, [.. group.Select(item => item.Card.Id)])
                {
                    MinimumQuantities = group.ToDictionary(item => item.Card.Id, item => item.Required)
                })
        ];
        IReadOnlyDictionary<InventoryAvailabilityKey, bool> stock;
        if (scopes.Length == 0)
        {
            stock = new Dictionary<InventoryAvailabilityKey, bool>();
        }
        else
        {
            Result<IReadOnlyDictionary<InventoryAvailabilityKey, bool>> lookup =
                await inventory.GetPositiveStockMapResultAsync(storeId, scopes, cancellationToken);
            if (lookup.IsFailure)
            {
                return Result.Failure<IReadOnlyList<ProductCardResponse>>(ProductErrors.StorefrontStockUnavailable);
            }

            stock = lookup.Value;
        }

        return cards.Select(card => card with
        {
            InStock = HasStoreOffer(card)
                && stock.GetValueOrDefault(new InventoryAvailabilityKey(
                    card.Id,
                    card.ListedVendorBranchId.GetValueOrDefault())),
            AccessRequestState = HasStoreOffer(card) ? ProductAccessRequestState.Active : card.AccessRequestState
        }).ToArray();
    }

    private static bool HasStoreOffer(ProductCardResponse card) =>
        card.ListedVendorBranchId.GetValueOrDefault() != Guid.Empty
        && card.ListedVendorProductId.GetValueOrDefault() != Guid.Empty;

    public static async Task<Result<IReadOnlyList<ProductCardResponse>>> ForRankingAsync(
        IInventoryAvailabilityApi inventory,
        IPricingQueryApi pricing,
        CatalogStorefrontContext storefront,
        StoreProductScope scope,
        IReadOnlyList<ProductCardResponse> cards,
        CancellationToken cancellationToken)
    {
        // A single active offer can be assigned without a price lookup. Several
        // offers must go through the same selection used for the displayed card.
        HashSet<Guid> multipleOffers = [.. scope.Offers.GroupBy(offer => offer.ProductId)
            .Where(group => group.Skip(1).Any()).Select(group => group.Key)];
        IReadOnlyList<ProductCardResponse> priced = await ProductCardVendorPrices.ApplyScopedAsync(
            pricing, [.. cards.Where(card => multipleOffers.Contains(card.Id))], scope,
            storefront.CustomerId, storefront.StoreId, cancellationToken);
        var pricedById = priced.ToDictionary(card => card.Id);
        ProductCardResponse[] selected = [.. cards.Select(card => pricedById.GetValueOrDefault(card.Id) ?? card)];
        return await ApplyAsync(inventory, storefront.StoreId,
            StorefrontProductPricing.CompleteOfferDetails(selected, scope), cancellationToken);
    }

    internal static int RequiredQuantity(ProductCardResponse card)
    {
        OrderQuantityDecision bounds = CatalogPresentationPolicy.DescribeStorefrontQuantity(
            card.MinOrderQuantity,
            card.OfferMinimumQuantity > 0 ? card.OfferMinimumQuantity : null,
            card.MaxOrderQuantity,
            card.PackSize);
        return bounds.FirstValidQuantity ?? int.MaxValue;
    }
}
