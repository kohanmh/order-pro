using OrderPro.Modules.Catalog.Domain.ReadModels.VendorProducts;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.ReadModels.VendorProducts;

internal sealed class VendorProductReadModelRepository(CatalogDbContext context)
    : IVendorProductReadModelRepository
{
    public async Task<VendorProductReadModel?> GetAsync(
        Guid vendorProductId,
        CancellationToken cancellationToken = default) =>
        await context.VendorProductReadModels.FindAsync([vendorProductId], cancellationToken);

    public void Insert(VendorProductReadModel vendorProductReadModel) =>
        context.VendorProductReadModels.Add(vendorProductReadModel);
}
