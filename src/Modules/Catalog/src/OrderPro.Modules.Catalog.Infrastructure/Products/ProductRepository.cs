using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductAudienceRestrictions;
using OrderPro.Modules.Catalog.Domain.Products.ProductCategoryMemberships;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal sealed class ProductRepository(CommandRepositoryContext<CatalogDbContext> session, CatalogDbContext context)
    : GenericCommandRepository<Product, Guid, CatalogDbContext>(session), IProductRepository
{
    public Task<Product?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetByIdAsync(id, cancellationToken);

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

        var rows = await ProjectAsync(x => slugs.Contains(x.Slug), x => new { x.Slug, x.Id }, cancellationToken);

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

        var rows = await ProjectAsync(x => skus.Contains(x.Sku), x => new { x.Sku, x.Id }, cancellationToken);

        return rows.ToDictionary(x => x.Sku, x => x.Id, StringComparer.Ordinal);
    }

    public void Insert(Product product) => Add(product);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id && x.IsActive, cancellationToken);

    public async Task<bool> AreAllActiveAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return true;
        }

        int count = await CountAsync(x => ids.Contains(x.Id) && x.IsActive, cancellationToken);
        return count == ids.Count;
    }

    public Task<bool> IsSlugTakenAsync(string slug, Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.Slug == slug && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public Task<bool> IsSkuTakenAsync(string sku, Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(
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
        SetOriginalValue(product, x => x.RowVersion, rowVersion);

    public async Task<IReadOnlyList<ProductCategoryMembership>> GetCategoryMembershipsByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await LoadRelatedAsync<ProductCategoryMembership>(item => ids.Contains(item.Id), cancellationToken);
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

        List<ProductCategoryMembership> candidates = await LoadRelatedAsync<ProductCategoryMembership>(item => productIds.Contains(item.ProductId) && categoryIds.Contains(item.CategoryId), cancellationToken);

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

        List<Guid> existing = await ProjectAsync(product => ids.Contains(product.Id), product => product.Id, cancellationToken);

        return existing.ToHashSet();
    }

    public void InsertCategoryMembership(ProductCategoryMembership membership) =>
        AddRelated(membership);

    public void RemoveCategoryMembership(ProductCategoryMembership membership) =>
        RemoveRelated(membership);

    public void ReplaceCategoryMemberships(Product product, IReadOnlyList<Guid> categoryIds)
    {
        HashSet<Guid> desired = [.. categoryIds.Where(id => id != Guid.Empty).Distinct()];

        foreach (ProductCategoryMembership membership in product.CategoryMemberships
            .Where(item => !desired.Contains(item.CategoryId))
            .ToList())
        {
            RemoveRelated(membership);
        }

        product.ReplaceCategoryMemberships(categoryIds);

        foreach (ProductCategoryMembership membership in product.CategoryMemberships)
        {
            if (!IsTracked(membership))
            {
                AddRelated(membership);
            }
        }
    }

    public void ReplaceAudienceRestrictions(
        Product product,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds)
    {
        HashSet<(CatalogAudienceKind Kind, Guid AudienceId)> desired = [];
        foreach (Guid audienceId in customerCategoryIds.Where(id => id != Guid.Empty).Distinct())
        {
            desired.Add((CatalogAudienceKind.CustomerCategory, audienceId));
        }

        foreach (Guid audienceId in storeCategoryIds.Where(id => id != Guid.Empty).Distinct())
        {
            desired.Add((CatalogAudienceKind.StoreCategory, audienceId));
        }

        foreach (ProductAudienceRestriction restriction in product.AudienceRestrictions
            .Where(item => !desired.Contains((item.Kind, item.AudienceId)))
            .ToList())
        {
            RemoveRelated(restriction);
        }

        product.ReplaceAudienceRestrictions(customerCategoryIds, storeCategoryIds);

        foreach (ProductAudienceRestriction restriction in product.AudienceRestrictions)
        {
            if (!IsTracked(restriction))
            {
                AddRelated(restriction);
            }
        }
    }
}
