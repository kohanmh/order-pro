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

    public async Task<IReadOnlySet<Guid>> GetPendingVendorProductIdsAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        IReadOnlyCollection<Guid> vendorProductIds,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || customerId == Guid.Empty || storeId == Guid.Empty
            || vendorProductIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        return (await context.ProductStockAlerts
                .Where(alert => alert.UserId == userId
                    && alert.CustomerId == customerId
                    && alert.StoreId == storeId
                    && alert.Status == ProductStockAlertStatus.Pending
                    && vendorProductIds.Contains(alert.VendorProductId))
                .Select(alert => alert.VendorProductId)
                .Distinct()
                .ToListAsync(cancellationToken))
            .ToHashSet();
    }

    public void Insert(ProductStockAlert alert) => context.ProductStockAlerts.Add(alert);
}
