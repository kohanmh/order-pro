using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Categories.CategoryMethodRestrictions;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Categories;

internal sealed class CategoryRepository(CatalogDbContext context) : ICategoryRepository
{
    public async Task<Category?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Categories.FindAsync([id], cancellationToken);

    public Task<Category?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Categories
            .Include(x => x.MethodRestrictions)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Category>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await context.Categories
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Category>> GetBySlugsForUpdateAsync(
        IReadOnlyCollection<string> slugs,
        CancellationToken cancellationToken = default)
    {
        if (slugs.Count == 0)
        {
            return [];
        }

        return await context.Categories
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

        var rows = await context.Categories
            .AsNoTracking()
            .Where(x => slugs.Contains(x.Slug))
            .Select(x => new { x.Slug, x.Id })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(x => x.Slug, x => x.Id, StringComparer.Ordinal);
    }

    public void Insert(Category category) => context.Categories.Add(category);

    public async Task<IReadOnlySet<Guid>> GetExistingIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new HashSet<Guid>();
        }

        List<Guid> existing = await context.Categories
            .AsNoTracking()
            .Where(category => ids.Contains(category.Id))
            .Select(category => category.Id)
            .ToListAsync(cancellationToken);

        return existing.ToHashSet();
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Categories.AnyAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Categories.AnyAsync(x => x.Id == id && x.IsActive, cancellationToken);

    public Task<bool> IsSlugTakenAsync(string slug, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.Categories.AnyAsync(
            x => x.Slug == slug && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public async Task<IReadOnlySet<Guid>> GetDescendantIdsAsync(
        Guid categoryId,
        CancellationToken cancellationToken = default)
    {
        List<CategoryLink> rows = await context.Categories
            .AsNoTracking()
            .Select(x => new CategoryLink(x.Id, x.ParentId))
            .ToListAsync(cancellationToken);

        var found = new HashSet<Guid>();
        var queue = new Queue<Guid>();
        queue.Enqueue(categoryId);
        while (queue.TryDequeue(out Guid parent))
        {
            foreach (CategoryLink child in rows.Where(x => x.ParentId == parent && found.Add(x.Id)))
            {
                queue.Enqueue(child.Id);
            }
        }

        return found;
    }

    public async Task<bool> WouldArchiveOrphanActiveProductsAsync(
        Guid categoryId,
        CancellationToken cancellationToken = default)
    {
        List<CategoryLink> categories = await context.Categories
            .AsNoTracking()
            .Where(x => x.IsActive)
            .Select(x => new CategoryLink(x.Id, x.ParentId))
            .ToListAsync(cancellationToken);

        if (categories.All(x => x.Id != categoryId))
        {
            return true;
        }

        var removed = new HashSet<Guid> { categoryId };
        var queue = new Queue<Guid>();
        queue.Enqueue(categoryId);
        while (queue.TryDequeue(out Guid parent))
        {
            foreach (CategoryLink child in categories.Where(x => x.ParentId == parent && removed.Add(x.Id)))
            {
                queue.Enqueue(child.Id);
            }
        }

        Guid[] activeProducts = await context.Products
            .AsNoTracking()
            .Where(x => x.IsActive)
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);

        List<ProductCategoryLink> links = await context.ProductCategories
            .AsNoTracking()
            .Where(x => activeProducts.Contains(x.ProductId))
            .Select(x => new ProductCategoryLink(x.ProductId, x.CategoryId))
            .ToListAsync(cancellationToken);

        var activeCategoryIds = categories.Select(x => x.Id).ToHashSet();

        return !links.GroupBy(x => x.ProductId).All(group =>
            !group.Any(link => removed.Contains(link.CategoryId))
            || group.Any(link => activeCategoryIds.Contains(link.CategoryId) && !removed.Contains(link.CategoryId)));
    }

    public void SetOriginalRowVersion(Category category, byte[] rowVersion) =>
        context.Entry(category).Property(x => x.RowVersion).OriginalValue = rowVersion;

    public async Task ReplaceMethodRestrictionsAsync(
        Guid categoryId,
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds,
        CancellationToken cancellationToken = default)
    {
        List<CategoryMethodRestriction> current = await context.CategoryMethodRestrictions
            .Where(item => item.CategoryId == categoryId)
            .ToListAsync(cancellationToken);

        HashSet<(CatalogMethodKind Kind, Guid MethodId)> desired = [];
        foreach (Guid methodId in paymentMethodIds.Where(id => id != Guid.Empty).Distinct())
        {
            desired.Add((CatalogMethodKind.Payment, methodId));
        }

        foreach (Guid methodId in deliveryMethodIds.Where(id => id != Guid.Empty).Distinct())
        {
            desired.Add((CatalogMethodKind.Delivery, methodId));
        }

        List<CategoryMethodRestriction> toRemove = [.. current.Where(item => !desired.Contains((item.Kind, item.MethodId)))];
        context.CategoryMethodRestrictions.RemoveRange(toRemove);

        var existing = current.Select(item => (item.Kind, item.MethodId)).ToHashSet();
        foreach ((CatalogMethodKind kind, Guid methodId) in desired)
        {
            if (!existing.Add((kind, methodId)))
            {
                continue;
            }

            context.CategoryMethodRestrictions.Add(
                CategoryMethodRestriction.Create(categoryId, kind, methodId));
        }
    }

    private sealed record CategoryLink(Guid Id, Guid? ParentId);

    private sealed record ProductCategoryLink(Guid ProductId, Guid CategoryId);
}
