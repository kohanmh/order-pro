using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;

namespace OrderPro.Modules.Catalog.Application.Categories.Commands.ImportCategories;

internal sealed class ImportCategoriesCommandHandler(
    ICategoryCommandRepository categoryRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ImportCategoriesCommand, ImportCategoriesResult>
{
    public async Task<Result<ImportCategoriesResult>> Handle(
        ImportCategoriesCommand request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ImportCategoryItem> items = request.Items;
        if (items.Count == 0)
        {
            return Result.Failure<ImportCategoriesResult>(CategoryErrors.EmptySelection);
        }

        DateTime now = dateTimeProvider.UtcNow;
        var results = new ImportCategoryItemResult[items.Count];

        Guid[] ids = [.. items.Select(item => item.Id).Distinct()];
        string[] slugs = [.. items
            .Select(item => item.Slug.Trim().ToLowerInvariant())
            .Where(slug => slug.Length > 0)
            .Distinct(StringComparer.Ordinal)];

        var categoriesById = (await categoryRepository.GetByIdsForUpdateAsync(ids, cancellationToken))
            .ToDictionary(x => x.Id);
        var categoriesBySlug = (await categoryRepository.GetBySlugsForUpdateAsync(slugs, cancellationToken))
            .GroupBy(x => x.Slug, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        foreach (Category category in categoriesBySlug.Values)
        {
            categoriesById.TryAdd(category.Id, category);
        }

        var slugOwners = new Dictionary<string, Guid>(
            await categoryRepository.GetSlugOwnersAsync(slugs, cancellationToken),
            StringComparer.Ordinal);

        var claimedSlugs = new HashSet<string>(StringComparer.Ordinal);
        var writtenIndexes = new List<int>();

        foreach (int i in OrderByParentDependency(items))
        {
            ImportCategoryItem item = items[i];
            Result<bool> apply = item.Action == ImportCategoryActions.Archive
                ? ApplyArchive(item, categoriesById, categoriesBySlug)
                : await ApplyUpsertAsync(
                    item,
                    categoriesById,
                    categoriesBySlug,
                    slugOwners,
                    claimedSlugs,
                    now,
                    cancellationToken);

            if (apply.IsFailure)
            {
                results[i] = new ImportCategoryItemResult(item.Id, false, apply.Error.Code);
                continue;
            }

            results[i] = new ImportCategoryItemResult(item.Id, true);
            if (apply.Value)
            {
                writtenIndexes.Add(i);
            }
        }

        if (writtenIndexes.Count == 0)
        {
            return new ImportCategoriesResult(results);
        }

        Result saveResult = await unitOfWork.SaveAsync(
            CategoryErrors.ConcurrencyConflict,
            CategoryErrors.SlugAlreadyExists,
            cancellationToken);

        if (saveResult.IsFailure)
        {
            foreach (int index in writtenIndexes)
            {
                results[index] = new ImportCategoryItemResult(items[index].Id, false, saveResult.Error.Code);
            }
        }

        return new ImportCategoriesResult(results);
    }

    private Result<bool> ApplyArchive(
        ImportCategoryItem item,
        Dictionary<Guid, Category> categoriesById,
        Dictionary<string, Category> categoriesBySlug)
    {
        Category? category = FindExisting(item, categoriesById, categoriesBySlug);
        if (category is null)
        {
            return false;
        }

        categoryRepository.SetOriginalRowVersion(category, category.RowVersion);
        category.Archive();
        return true;
    }

    private async Task<Result<bool>> ApplyUpsertAsync(
        ImportCategoryItem item,
        Dictionary<Guid, Category> categoriesById,
        Dictionary<string, Category> categoriesBySlug,
        Dictionary<string, Guid> slugOwners,
        HashSet<string> claimedSlugs,
        DateTime now,
        CancellationToken cancellationToken)
    {
        string slug = item.Slug.Trim().ToLowerInvariant();
        if (slug.Length == 0)
        {
            return Result.Failure<bool>(CategoryErrors.SlugRequired);
        }

        Guid? parentId = item.ParentId is Guid parent && parent != Guid.Empty ? parent : null;
        // Tax rates are imported separately; FK Restrict would block category staging.
        Guid? taxRateId = null;

        if (parentId.HasValue
            && !categoriesById.ContainsKey(parentId.Value)
            && !await categoryRepository.ExistsAsync(parentId.Value, cancellationToken))
        {
            return Result.Failure<bool>(CategoryErrors.ParentNotFound);
        }

        Category? existing = FindExisting(item, categoriesById, categoriesBySlug);
        if (existing is not null)
        {
            IReadOnlySet<Guid> descendants = await categoryRepository.GetDescendantIdsAsync(
                existing.Id,
                cancellationToken);

            Result update = existing.Update(
                item.Name,
                item.Slug,
                parentId,
                descendants,
                item.ImagePath,
                item.SortOrder,
                taxRateId,
                item.IsActive);

            if (update.IsFailure)
            {
                return Result.Failure<bool>(update.Error);
            }

            if (IsTakenByOther(slugOwners, slug, existing.Id) || !claimedSlugs.Add(slug))
            {
                return Result.Failure<bool>(CategoryErrors.SlugAlreadyExists);
            }

            categoryRepository.SetOriginalRowVersion(existing, existing.RowVersion);
            slugOwners[slug] = existing.Id;
            categoriesById[existing.Id] = existing;
            categoriesBySlug[slug] = existing;
            return true;
        }

        if (IsTakenByOther(slugOwners, slug, item.Id) || !claimedSlugs.Add(slug))
        {
            return Result.Failure<bool>(CategoryErrors.SlugAlreadyExists);
        }

        Result<Category> createResult = Category.Create(item.Id, item.Name, item.Slug, parentId, now);
        if (createResult.IsFailure)
        {
            return Result.Failure<bool>(createResult.Error);
        }

        Category category = createResult.Value;
        Result configured = category.Update(
            item.Name,
            item.Slug,
            parentId,
            new HashSet<Guid>(),
            item.ImagePath,
            item.SortOrder,
            taxRateId,
            item.IsActive);

        if (configured.IsFailure)
        {
            return Result.Failure<bool>(configured.Error);
        }

        categoryRepository.Add(category);
        categoriesById[category.Id] = category;
        categoriesBySlug[slug] = category;
        slugOwners[slug] = category.Id;
        return true;
    }

    private static Category? FindExisting(
        ImportCategoryItem item,
        Dictionary<Guid, Category> categoriesById,
        Dictionary<string, Category> categoriesBySlug)
    {
        if (categoriesById.TryGetValue(item.Id, out Category? byId))
        {
            return byId;
        }

        string slug = item.Slug.Trim().ToLowerInvariant();
        return slug.Length > 0 && categoriesBySlug.TryGetValue(slug, out Category? bySlug)
            ? bySlug
            : null;
    }

    private static bool IsTakenByOther(Dictionary<string, Guid> owners, string key, Guid selfId) =>
        owners.TryGetValue(key, out Guid ownerId) && ownerId != selfId;

    /// <summary>
    /// Parents in the same request must be applied before children so EF can insert FK order correctly.
    /// </summary>
    private static List<int> OrderByParentDependency(IReadOnlyList<ImportCategoryItem> items)
    {
        HashSet<Guid> batchIds = [.. items.Select(item => item.Id)];
        var remaining = new List<int>(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            remaining.Add(i);
        }

        var ordered = new List<int>(items.Count);
        var readyIds = new HashSet<Guid>();

        while (remaining.Count > 0)
        {
            int before = remaining.Count;
            for (int r = remaining.Count - 1; r >= 0; r--)
            {
                int index = remaining[r];
                Guid? parentId = items[index].ParentId is Guid parent && parent != Guid.Empty
                    ? parent
                    : null;

                if (parentId.HasValue
                    && batchIds.Contains(parentId.Value)
                    && parentId.Value != items[index].Id
                    && !readyIds.Contains(parentId.Value))
                {
                    continue;
                }

                ordered.Add(index);
                readyIds.Add(items[index].Id);
                remaining.RemoveAt(r);
            }

            if (remaining.Count == before)
            {
                ordered.AddRange(remaining);
                break;
            }
        }

        return ordered;
    }
}
