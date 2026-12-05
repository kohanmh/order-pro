namespace OrderPro.Modules.Catalog.Domain.ProductStockAlerts;

public interface IProductStockAlertRepository
{
    Task<bool> ExistsPendingAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        Guid vendorProductId,
        CancellationToken cancellationToken = default);

    void Insert(ProductStockAlert alert);
}
