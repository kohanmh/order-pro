using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductCategoryMemberships;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Categories.CategoryMethodRestrictions;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Categories;

internal sealed class CategoryRepository(CommandRepositoryContext<CatalogDbContext> session)
    : GenericCommandRepository<Category, Guid, CatalogDbContext>(session), ICategoryRepository
{
    public Task<Category?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetByIdAsync(id, cancellationToken);

    public Task<Category?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        LoadWithAsync(x => x.Id == id, x => x.MethodRestrictions, cancellationToken);

    public async Task<IReadOnlyList<Category>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await LoadAsync(x => ids.Contains(x.Id), cancellationToken);
    }

    public async Task<IReadOnlyList<Category>> GetBySlugsForUpdateAsync(
        IReadOnlyCollection<string> slugs,
        CancellationToken cancellationToken = default)
    {
        if (slugs.Count == 0)
        {
            return [];
        }

        return await LoadAsync(x => slugs.Contains(x.Slug), cancellationToken);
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

    public void Insert(Category category) => Add(category);

    public async Task<IReadOnlySet<Guid>> GetExistingIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new HashSet<Guid>();
        }

        List<Guid> existing = await ProjectAsync(category => ids.Contains(category.Id), category => category.Id, cancellationToken);

        return existing.ToHashSet();
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id && x.IsActive, cancellationToken);

    public Task<bool> IsSlugTakenAsync(string slug, Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.Slug == slug && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public async Task<IReadOnlySet<Guid>> GetDescendantIdsAsync(
        Guid categoryId,
        CancellationToken cancellationToken = default)
    {
        List<CategoryLink> rows = await ProjectAsync(_ => true, x => new CategoryLink(x.Id, x.ParentId), cancellationToken);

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
        List<CategoryLink> categories = await ProjectAsync(x => x.IsActive, x => new CategoryLink(x.Id, x.ParentId), cancellationToken);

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

        List<Guid> activeProducts = await ProjectRelatedAsync<Product, Guid>(x => x.IsActive, x => x.Id, cancellationToken);

        List<ProductCategoryLink> links = await ProjectRelatedAsync<ProductCategoryMembership, ProductCategoryLink>(x => activeProducts.Contains(x.ProductId), x => new ProductCategoryLink(x.ProductId, x.CategoryId), cancellationToken);

        var activeCategoryIds = categories.Select(x => x.Id).ToHashSet();

        return !links.GroupBy(x => x.ProductId).All(group =>
            !group.Any(link => removed.Contains(link.CategoryId))
            || group.Any(link => activeCategoryIds.Contains(link.CategoryId) && !removed.Contains(link.CategoryId)));
    }

    public void SetOriginalRowVersion(Category category, byte[] rowVersion) =>
        SetOriginalValue(category, x => x.RowVersion, rowVersion);

    public async Task ReplaceMethodRestrictionsAsync(
        Guid categoryId,
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds,
        CancellationToken cancellationToken = default)
    {
        List<CategoryMethodRestriction> current = await LoadRelatedAsync<CategoryMethodRestriction>(item => item.CategoryId == categoryId, cancellationToken);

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
        RemoveRelatedRange(toRemove);

        var existing = current.Select(item => (item.Kind, item.MethodId)).ToHashSet();
        foreach ((CatalogMethodKind kind, Guid methodId) in desired)
        {
            if (!existing.Add((kind, methodId)))
            {
                continue;
            }

            AddRelated(
                CategoryMethodRestriction.Create(categoryId, kind, methodId));
        }
    }

    private sealed record CategoryLink(Guid Id, Guid? ParentId);

    private sealed record ProductCategoryLink(Guid ProductId, Guid CategoryId);
}
