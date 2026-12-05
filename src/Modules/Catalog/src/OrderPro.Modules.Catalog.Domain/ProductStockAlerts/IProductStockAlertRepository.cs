namespace OrderPro.Modules.Catalog.Domain.ProductStockAlerts;

public interface IProductStockAlertRepository
{
    Task<bool> ExistsPendingAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        Guid vendorProductId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlySet<Guid>> GetPendingVendorProductIdsAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        IReadOnlyCollection<Guid> vendorProductIds,
        CancellationToken cancellationToken = default);

    void Insert(ProductStockAlert alert);
}
