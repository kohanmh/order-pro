using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal sealed class ProductRepository(CatalogDbContext context) : IProductRepository
{
    public async Task<Product?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Products.FindAsync([id], cancellationToken);

    public Task<Product?> GetBySkuAsync(string sku, CancellationToken cancellationToken = default) =>
        context.Products
            .Include(x => x.CategoryMemberships)
            .FirstOrDefaultAsync(x => x.Sku == sku, cancellationToken);

    public Task<Product?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Products
            .Include(x => x.CategoryMemberships)
            .Include(x => x.AudienceRestrictions)
            .Include(x => x.Images)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(Product product) => context.Products.Add(product);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Products.AnyAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Products.AnyAsync(x => x.Id == id && x.IsActive, cancellationToken);

    public async Task<bool> AreAllActiveAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return true;
        }

        int count = await context.Products.CountAsync(x => ids.Contains(x.Id) && x.IsActive, cancellationToken);
        return count == ids.Count;
    }

    public Task<bool> IsSlugTakenAsync(string slug, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.Products.AnyAsync(
            x => x.Slug == slug && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public Task<bool> IsSkuTakenAsync(string sku, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.Products.AnyAsync(
            x => x.Sku == sku && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public async Task<IReadOnlyList<Product>> GetActiveWithoutCategoryAsync(
        CancellationToken cancellationToken = default) =>
        await context.Products
            .Include(x => x.CategoryMemberships)
            .Where(product => product.IsActive && !context.ProductCategories.Any(link => link.ProductId == product.Id))
            .OrderBy(product => product.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Product>> GetForSearchRebuildAsync(
        int limit,
        CancellationToken cancellationToken = default) =>
        await context.Products
            .OrderBy(x => x.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public void SetOriginalRowVersion(Product product, byte[] rowVersion) =>
        context.Entry(product).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
