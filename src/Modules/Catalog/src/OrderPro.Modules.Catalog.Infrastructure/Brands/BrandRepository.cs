using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Brands;

internal sealed class BrandRepository(CatalogDbContext context) : IBrandRepository
{
    public async Task<Brand?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Brands.FindAsync([id], cancellationToken);

    public Task<Brand?> GetByNameAsync(string name, CancellationToken cancellationToken = default) =>
        context.Brands.FirstOrDefaultAsync(x => x.Name == name, cancellationToken);

    public async Task<IReadOnlyList<Brand>> GetBySlugsForUpdateAsync(
        IReadOnlyCollection<string> slugs,
        CancellationToken cancellationToken = default)
    {
        if (slugs.Count == 0)
        {
            return [];
        }

        return await context.Brands
            .Where(x => slugs.Contains(x.Slug))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, Guid>> GetSlugOwnersAsync(
        IReadOnlyCollection<string> slugs,
        CancellationToken cancellationToken = default)
    {
        if (slugs.Count == 0)
        {
            return new Dictionary<string, Guid>(StringComparer.Ordinal);
        }

        var rows = await context.Brands
            .AsNoTracking()
            .Where(x => slugs.Contains(x.Slug))
            .Select(x => new { x.Slug, x.Id })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(x => x.Slug, x => x.Id, StringComparer.Ordinal);
    }

    public void Insert(Brand brand) => context.Brands.Add(brand);

    public void Delete(Brand brand) => context.Brands.Remove(brand);

    public Task<bool> IsSlugTakenAsync(string slug, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.Brands.AnyAsync(
            x => x.Slug == slug && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(Brand brand, byte[] rowVersion) =>
        context.Entry(brand).Property(x => x.RowVersion).OriginalValue = rowVersion;
}