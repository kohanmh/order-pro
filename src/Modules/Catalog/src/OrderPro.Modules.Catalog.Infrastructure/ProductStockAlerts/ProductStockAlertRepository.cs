using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.ProductStockAlerts;

internal sealed class ProductStockAlertRepository(CatalogDbContext context) : IProductStockAlertRepository
{
    public Task<bool> ExistsPendingAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        Guid vendorProductId,
        CancellationToken cancellationToken = default) =>
        context.ProductStockAlerts.AnyAsync(
            alert => alert.VendorProductId == vendorProductId
                && alert.UserId == userId
                && alert.CustomerId == customerId
                && alert.StoreId == storeId
                && alert.Status == ProductStockAlertStatus.Pending,
            cancellationToken);

    public void Insert(ProductStockAlert alert) => context.ProductStockAlerts.Add(alert);
}
