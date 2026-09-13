using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Brands;

internal sealed class BrandRepository(CatalogDbContext context) : IBrandRepository
{
    public async Task<Brand?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Brands.FindAsync([id], cancellationToken);

    public void Insert(Brand brand) => context.Brands.Add(brand);

    public void Delete(Brand brand) => context.Brands.Remove(brand);
}