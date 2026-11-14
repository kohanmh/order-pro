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

    public async Task<IReadOnlyList<Product>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await context.Products
            .Include(x => x.CategoryMemberships)
            .Include(x => x.AudienceRestrictions)
            .Include(x => x.Images)
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Product>> GetBySkusForUpdateAsync(
        IReadOnlyCollection<string> skus,
        CancellationToken cancellationToken = default)
    {
        if (skus.Count == 0)
        {
            return [];
        }

        return await context.Products
            .Include(x => x.CategoryMemberships)
            .Include(x => x.AudienceRestrictions)
            .Include(x => x.Images)
            .Where(x => skus.Contains(x.Sku))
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

        var rows = await context.Products
            .AsNoTracking()
            .Where(x => slugs.Contains(x.Slug))
            .Select(x => new { x.Slug, x.Id })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(x => x.Slug, x => x.Id, StringComparer.Ordinal);
    }

    public async Task<IReadOnlyDictionary<string, Guid>> GetSkuOwnersAsync(
        IReadOnlyCollection<string> skus,
        CancellationToken cancellationToken = default)
    {
        if (skus.Count == 0)
        {
            return new Dictionary<string, Guid>(StringComparer.Ordinal);
        }

        var rows = await context.Products
            .AsNoTracking()
            .Where(x => skus.Contains(x.Sku))
            .Select(x => new { x.Sku, x.Id })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(x => x.Sku, x => x.Id, StringComparer.Ordinal);
    }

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

    public async Task<IReadOnlyList<ProductCategoryMembership>> GetCategoryMembershipsByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await context.ProductCategories
            .Where(item => ids.Contains(item.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProductCategoryMembership>> GetCategoryMembershipsByPairsAsync(
        IReadOnlyCollection<(Guid ProductId, Guid CategoryId)> pairs,
        CancellationToken cancellationToken = default)
    {
        if (pairs.Count == 0)
        {
            return [];
        }

        Guid[] productIds = [.. pairs.Select(pair => pair.ProductId).Distinct()];
        Guid[] categoryIds = [.. pairs.Select(pair => pair.CategoryId).Distinct()];

        List<ProductCategoryMembership> candidates = await context.ProductCategories
            .Where(item => productIds.Contains(item.ProductId) && categoryIds.Contains(item.CategoryId))
            .ToListAsync(cancellationToken);

        HashSet<(Guid ProductId, Guid CategoryId)> wanted = [.. pairs];
        return [.. candidates.Where(item => wanted.Contains((item.ProductId, item.CategoryId)))];
    }

    public async Task<IReadOnlySet<Guid>> GetExistingIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new HashSet<Guid>();
        }

        List<Guid> existing = await context.Products
            .AsNoTracking()
            .Where(product => ids.Contains(product.Id))
            .Select(product => product.Id)
            .ToListAsync(cancellationToken);

        return existing.ToHashSet();
    }

    public void InsertCategoryMembership(ProductCategoryMembership membership) =>
        context.ProductCategories.Add(membership);

    public void RemoveCategoryMembership(ProductCategoryMembership membership) =>
        context.ProductCategories.Remove(membership);

    public async Task ReplaceCategoryMembershipsAsync(
        Guid productId,
        IReadOnlyList<Guid> categoryIds,
        CancellationToken cancellationToken = default)
    {
        List<ProductCategoryMembership> current = await context.ProductCategories
            .Where(item => item.ProductId == productId)
            .ToListAsync(cancellationToken);

        HashSet<Guid> desired = [.. categoryIds.Where(id => id != Guid.Empty).Distinct()];
        List<ProductCategoryMembership> toRemove = [.. current.Where(item => !desired.Contains(item.CategoryId))];
        context.ProductCategories.RemoveRange(toRemove);

        var existing = current.Select(item => item.CategoryId).ToHashSet();
        foreach (Guid categoryId in desired)
        {
            if (!existing.Add(categoryId))
            {
                continue;
            }

            context.ProductCategories.Add(ProductCategoryMembership.Create(productId, categoryId));
        }
    }

    public async Task ReplaceAudienceRestrictionsAsync(
        Guid productId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        CancellationToken cancellationToken = default)
    {
        List<ProductAudienceRestriction> current = await context.ProductAudienceRestrictions
            .Where(item => item.ProductId == productId)
            .ToListAsync(cancellationToken);

        HashSet<(CatalogAudienceKind Kind, Guid AudienceId)> desired = [];
        foreach (Guid audienceId in customerCategoryIds.Where(id => id != Guid.Empty).Distinct())
        {
            desired.Add((CatalogAudienceKind.CustomerCategory, audienceId));
        }

        foreach (Guid audienceId in storeCategoryIds.Where(id => id != Guid.Empty).Distinct())
        {
            desired.Add((CatalogAudienceKind.StoreCategory, audienceId));
        }

        List<ProductAudienceRestriction> toRemove =
            [.. current.Where(item => !desired.Contains((item.Kind, item.AudienceId)))];
        context.ProductAudienceRestrictions.RemoveRange(toRemove);

        var existing = current.Select(item => (item.Kind, item.AudienceId)).ToHashSet();
        foreach ((CatalogAudienceKind kind, Guid audienceId) in desired)
        {
            if (!existing.Add((kind, audienceId)))
            {
                continue;
            }

            context.ProductAudienceRestrictions.Add(
                ProductAudienceRestriction.Create(productId, kind, audienceId));
        }
    }
}
