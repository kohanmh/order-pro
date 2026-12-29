using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.ProductStockAlerts;

internal sealed class ProductStockAlertRepository(CommandRepositoryContext<CatalogDbContext> session)
    : GenericCommandRepository<ProductStockAlert, Guid, CatalogDbContext>(session), IProductStockAlertRepository
{
    public Task<bool> ExistsPendingAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        Guid vendorProductId,
        CancellationToken cancellationToken = default) =>
        ExistsAsync(
            alert => alert.VendorProductId == vendorProductId
                && alert.UserId == userId
                && alert.CustomerId == customerId
                && alert.StoreId == storeId
                && alert.Status == ProductStockAlertStatus.Pending,
            cancellationToken);

    public void Insert(ProductStockAlert alert) => Add(alert);
}
