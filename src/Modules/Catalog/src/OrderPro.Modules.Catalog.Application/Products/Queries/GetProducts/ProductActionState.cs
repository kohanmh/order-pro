namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

public enum ProductActionState
{
    RequestActivation = 1,
    ActivationPending = 2,
    NotifyWhenAvailable = 3,
    StockAlertRegistered = 4,
    ReadyToOrder = 5
}
