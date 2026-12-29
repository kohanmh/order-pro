using OrderPro.Modules.Catalog.Application.ProductStockAlerts.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class CatalogStockAlert
{
    public static Guid? EligibleVendorProductId(ProductCardResponse card) =>
        card.InStock == false && card.ListedVendorProductId is Guid id && id != Guid.Empty
            && (card.MaxOrderQuantity <= 0 || StorefrontStock.RequiredQuantity(card) <= card.MaxOrderQuantity)
            ? id
            : null;

    public static ProductStockAlertState Resolve(
        ProductCardResponse card,
        IReadOnlySet<Guid> pendingVendorProductIds)
    {
        if (EligibleVendorProductId(card) is not Guid id)
        {
            return ProductStockAlertState.NotApplicable;
        }

        return pendingVendorProductIds.Contains(id)
            ? ProductStockAlertState.RequestRegistered
            : ProductStockAlertState.NotifyWhenAvailable;
    }

    public static async Task<IReadOnlyList<ProductCardResponse>> ApplyAsync(
        IProductStockAlertQueryRepository alerts,
        IReadOnlyList<ProductCardResponse> cards,
        Guid userId,
        CatalogStorefrontContext storefront,
        CancellationToken cancellationToken)
    {
        Guid[] eligibleIds = [.. cards.Select(EligibleVendorProductId).OfType<Guid>().Distinct()];
        if (eligibleIds.Length == 0)
        {
            return cards;
        }

        IReadOnlySet<Guid> pending = await alerts.GetPendingVendorProductIdsAsync(
            userId, storefront.CustomerId, storefront.StoreId, eligibleIds, cancellationToken);
        return [.. cards.Select(card => card with { StockAlertState = Resolve(card, pending) })];
    }
}
