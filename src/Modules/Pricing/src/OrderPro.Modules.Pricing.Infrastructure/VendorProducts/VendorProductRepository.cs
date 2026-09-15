using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Infrastructure.Database;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorProducts;

internal sealed class VendorProductRepository(PricingDbContext context) : IVendorProductRepository
{
    public async Task<VendorProduct?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.VendorProducts.FindAsync([id], cancellationToken);

    public void Insert(VendorProduct vendorProduct) => context.VendorProducts.Add(vendorProduct);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.VendorProducts.AnyAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.VendorProducts.AnyAsync(x => x.Id == id && x.IsActive, cancellationToken);

    public Task<bool> ExistsForBranchAndProductAsync(
        Guid vendorBranchId,
        Guid productId,
        Guid? excludeId,
        CancellationToken cancellationToken = default) =>
        context.VendorProducts.AnyAsync(
            x => x.VendorBranchId == vendorBranchId
                && x.ProductId == productId
                && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(VendorProduct vendorProduct, byte[] rowVersion) =>
        context.Entry(vendorProduct).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
