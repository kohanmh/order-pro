namespace OrderPro.Modules.Catalog.Domain.ProductStockAlerts;

public interface IProductStockAlertCommandRepository : IGenericCommandRepository<ProductStockAlert, Guid>
{
    Task<bool> ExistsPendingAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        Guid vendorProductId,
        CancellationToken cancellationToken = default);

}
