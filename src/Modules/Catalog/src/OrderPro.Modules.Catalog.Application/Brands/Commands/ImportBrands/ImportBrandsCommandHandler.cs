using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.ImportBrands;

internal sealed class ImportBrandsCommandHandler(
    IBrandCommandRepository brandRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ImportBrandsCommand, ImportBrandsResult>
{
    public async Task<Result<ImportBrandsResult>> Handle(
        ImportBrandsCommand request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ImportBrandItem> items = request.Items;
        if (items.Count == 0)
        {
            return Result.Failure<ImportBrandsResult>(BrandErrors.EmptySelection);
        }

        DateTime now = dateTimeProvider.UtcNow;
        var results = new ImportBrandItemResult[items.Count];

        string[] slugs = [.. items
            .Select(item => item.Slug.Trim().ToLowerInvariant())
            .Where(slug => slug.Length > 0)
            .Distinct(StringComparer.Ordinal)];

        var brandsBySlug = (await brandRepository.GetBySlugsForUpdateAsync(slugs, cancellationToken))
            .GroupBy(x => x.Slug, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var slugOwners = new Dictionary<string, Guid>(
            await brandRepository.GetSlugOwnersAsync(slugs, cancellationToken),
            StringComparer.Ordinal);

        var claimedSlugs = new HashSet<string>(StringComparer.Ordinal);
        var writtenIndexes = new List<int>();

        for (int i = 0; i < items.Count; i++)
        {
            ImportBrandItem item = items[i];
            Result<bool> apply = item.Action == ImportBrandActions.Archive
                ? ApplyArchive(item, brandsBySlug)
                : ApplyUpsert(item, brandsBySlug, slugOwners, claimedSlugs, now);

            if (apply.IsFailure)
            {
                results[i] = new ImportBrandItemResult(item.Id, false, apply.Error.Code);
                continue;
            }

            results[i] = new ImportBrandItemResult(item.Id, true);
            if (apply.Value)
            {
                writtenIndexes.Add(i);
            }
        }

        if (writtenIndexes.Count == 0)
        {
            return new ImportBrandsResult(results);
        }

        Result saveResult = await unitOfWork.SaveAsync(
            BrandErrors.ConcurrencyConflict,
            BrandErrors.SlugAlreadyExists,
            cancellationToken);

        if (saveResult.IsFailure)
        {
            foreach (int index in writtenIndexes)
            {
                results[index] = new ImportBrandItemResult(items[index].Id, false, saveResult.Error.Code);
            }
        }

        return new ImportBrandsResult(results);
    }

    private Result<bool> ApplyArchive(
        ImportBrandItem item,
        Dictionary<string, Brand> brandsBySlug)
    {
        string slug = item.Slug.Trim().ToLowerInvariant();
        if (slug.Length == 0 || !brandsBySlug.TryGetValue(slug, out Brand? brand))
        {
            return false;
        }

        brandRepository.SetOriginalRowVersion(brand, brand.RowVersion);
        brand.Archive();
        return true;
    }

    private Result<bool> ApplyUpsert(
        ImportBrandItem item,
        Dictionary<string, Brand> brandsBySlug,
        Dictionary<string, Guid> slugOwners,
        HashSet<string> claimedSlugs,
        DateTime now)
    {
        string slug = item.Slug.Trim().ToLowerInvariant();
        if (slug.Length == 0)
        {
            return Result.Failure<bool>(BrandErrors.SlugRequired);
        }

        if (brandsBySlug.TryGetValue(slug, out Brand? existing))
        {
            existing.Update(
                item.Name,
                item.Slug,
                item.LatinName,
                item.ImagePath,
                item.Priority,
                item.IsActive,
                item.IsFavourite,
                item.OutSourceId);

            if (!claimedSlugs.Add(slug))
            {
                return Result.Failure<bool>(BrandErrors.SlugAlreadyExists);
            }

            brandRepository.SetOriginalRowVersion(existing, existing.RowVersion);
            slugOwners[slug] = existing.Id;
            return true;
        }

        if (IsTakenByOther(slugOwners, slug) || !claimedSlugs.Add(slug))
        {
            return Result.Failure<bool>(BrandErrors.SlugAlreadyExists);
        }

        var brand = Brand.Create(
            item.Name,
            item.Slug,
            now,
            item.LatinName,
            item.ImagePath,
            item.Priority,
            item.IsFavourite);

        brand.Update(
            item.Name,
            item.Slug,
            item.LatinName,
            item.ImagePath,
            item.Priority,
            item.IsActive,
            item.IsFavourite,
            item.OutSourceId);

        brandRepository.Add(brand);
        brandsBySlug[slug] = brand;
        slugOwners[slug] = brand.Id;
        return true;
    }

    private static bool IsTakenByOther(Dictionary<string, Guid> owners, string key) => owners.ContainsKey(key);
}
