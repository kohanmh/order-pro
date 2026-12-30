using OrderPro.Modules.Catalog.Domain.VendorProductReadModels;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.ReadModels.VendorProducts;

internal sealed class VendorProductReadModelRepository(CatalogDbContext context)
    : IVendorProductReadModelRepository
{
    public async Task<VendorProductReadModel?> GetAsync(
        Guid vendorProductId,
        CancellationToken cancellationToken = default) =>
        await context.Set<VendorProductReadModel>().FindAsync([vendorProductId], cancellationToken);

    public void Insert(VendorProductReadModel vendorProductReadModel) =>
        context.Set<VendorProductReadModel>().Add(vendorProductReadModel);
}
