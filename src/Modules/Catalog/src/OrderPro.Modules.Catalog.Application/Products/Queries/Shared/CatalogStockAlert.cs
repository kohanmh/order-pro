using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class CatalogStockAlert
{
    public static Guid? EligibleVendorProductId(ProductCardResponse card) =>
        card.InStock == false && card.ListedVendorProductId is Guid id && id != Guid.Empty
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
}
