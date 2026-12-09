using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class CatalogProductAction
{
    public static ProductActionState? Resolve(
        ProductAccessRequestState? access,
        bool? inStock,
        ProductStockAlertState alert) =>
        (access, inStock, alert) switch
        {
            (ProductAccessRequestState.ActivationRequired, _, _) => ProductActionState.RequestActivation,
            (ProductAccessRequestState.ActivationPending, _, _) => ProductActionState.ActivationPending,
            (ProductAccessRequestState.Active, true, _) => ProductActionState.ReadyToOrder,
            (ProductAccessRequestState.Active, false, ProductStockAlertState.NotApplicable) => ProductActionState.NotifyWhenAvailable,
            (ProductAccessRequestState.Active, false, ProductStockAlertState.NotifyWhenAvailable) => ProductActionState.NotifyWhenAvailable,
            (ProductAccessRequestState.Active, false, ProductStockAlertState.RequestRegistered) => ProductActionState.StockAlertRegistered,
            _ => null
        };
}
