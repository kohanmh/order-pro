using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.ImportProducts;

internal sealed class ImportProductsCommandHandler(
    IProductRepository productRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ImportProductsCommand, ImportProductsResult>
{
    public async Task<Result<ImportProductsResult>> Handle(
        ImportProductsCommand request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ImportProductItem> items = request.Items;
        if (items.Count == 0)
        {
            return Result.Failure<ImportProductsResult>(ProductErrors.EmptySelection);
        }

        DateTime now = dateTimeProvider.UtcNow;
        var results = new ImportProductItemResult[items.Count];

        string[] skus = [.. items
            .Select(item => item.Sku.Trim().ToUpperInvariant())
            .Where(sku => sku.Length > 0)
            .Distinct(StringComparer.Ordinal)];

        var productsBySku = (await productRepository.GetBySkusForUpdateAsync(skus, cancellationToken))
            .GroupBy(x => x.Sku, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var slugOwners = new Dictionary<string, Guid>(
            await productRepository.GetSlugOwnersAsync(
                [.. items
                    .Where(item => item.Action != ImportProductActions.Archive)
                    .Select(item => item.Slug.Trim().ToLowerInvariant())
                    .Where(slug => slug.Length > 0)
                    .Distinct(StringComparer.Ordinal)],
                cancellationToken),
            StringComparer.Ordinal);

        var skuOwners = new Dictionary<string, Guid>(
            await productRepository.GetSkuOwnersAsync(skus, cancellationToken),
            StringComparer.Ordinal);

        var claimedSkus = new HashSet<string>(StringComparer.Ordinal);
        var claimedSlugs = new HashSet<string>(StringComparer.Ordinal);
        var writtenIndexes = new List<int>();

        for (int i = 0; i < items.Count; i++)
        {
            ImportProductItem item = items[i];
            Result<bool> apply = item.Action == ImportProductActions.Archive
                ? ApplyArchive(item, productsBySku, now)
                : ApplyUpsert(item, productsBySku, slugOwners, skuOwners, claimedSlugs, claimedSkus, now);

            if (apply.IsFailure)
            {
                results[i] = new ImportProductItemResult(item.Id, false, apply.Error.Code);
                continue;
            }

            results[i] = new ImportProductItemResult(item.Id, true);
            if (apply.Value)
            {
                writtenIndexes.Add(i);
            }
        }

        if (writtenIndexes.Count == 0)
        {
            return new ImportProductsResult(results);
        }

        Result saveResult = await unitOfWork.SaveAsync(
            ProductErrors.ConcurrencyConflict,
            ProductErrors.SlugAlreadyExists,
            cancellationToken);

        if (saveResult.IsFailure)
        {
            foreach (int index in writtenIndexes)
            {
                results[index] = new ImportProductItemResult(items[index].Id, false, saveResult.Error.Code);
            }
        }

        return new ImportProductsResult(results);
    }

    private Result<bool> ApplyArchive(
        ImportProductItem item,
        Dictionary<string, Product> productsBySku,
        DateTime now)
    {
        string sku = item.Sku.Trim().ToUpperInvariant();
        if (sku.Length == 0 || !productsBySku.TryGetValue(sku, out Product? product))
        {
            // Delete target absent — ok, but no DB write.
            return false;
        }

        productRepository.SetOriginalRowVersion(product, product.RowVersion);
        product.Archive(now);
        return true;
    }

    private Result<bool> ApplyUpsert(
        ImportProductItem item,
        Dictionary<string, Product> productsBySku,
        Dictionary<string, Guid> slugOwners,
        Dictionary<string, Guid> skuOwners,
        HashSet<string> claimedSlugs,
        HashSet<string> claimedSkus,
        DateTime now)
    {
        if (!ProductUnitParser.TryParse(item.Unit, out ProductUnit unit))
        {
            return Result.Failure<bool>(ProductErrors.InvalidUnit);
        }

        string slug = item.Slug.Trim().ToLowerInvariant();
        string sku = item.Sku.Trim().ToUpperInvariant();
        if (sku.Length == 0)
        {
            return Result.Failure<bool>(ProductErrors.SkuAlreadyExists);
        }

        if (productsBySku.TryGetValue(sku, out Product? existing))
        {
            bool isActive = item.IsActive && existing.CategoryMemberships.Count > 0;
            Result configure = existing.Configure(
                item.Name,
                item.Slug,
                item.Sku,
                item.Barcode,
                brandId: null,
                taxRateId: null,
                item.Description,
                unit,
                item.MinOrderQuantity,
                item.MaxOrderQuantity,
                item.PackSize,
                item.PiecesPerCarton,
                item.Price,
                isActive,
                item.IsFeatured,
                item.SortOrder,
                item.OutsourceId,
                now);

            if (configure.IsFailure)
            {
                return Result.Failure<bool>(configure.Error);
            }

            if (IsTakenByOther(slugOwners, slug, existing.Id) || !claimedSlugs.Add(slug))
            {
                return Result.Failure<bool>(ProductErrors.SlugAlreadyExists);
            }

            if (!claimedSkus.Add(sku))
            {
                return Result.Failure<bool>(ProductErrors.SkuAlreadyExists);
            }

            productRepository.SetOriginalRowVersion(existing, existing.RowVersion);
            slugOwners[slug] = existing.Id;
            return true;
        }

        Result<Product> createResult = Product.Create(
            item.Name,
            item.Slug,
            item.Sku,
            unit,
            item.MinOrderQuantity,
            item.MaxOrderQuantity,
            item.PackSize,
            item.PiecesPerCarton,
            item.Price,
            now);

        if (createResult.IsFailure)
        {
            return Result.Failure<bool>(createResult.Error);
        }

        Product product = createResult.Value;
        Result configureNew = product.Configure(
            item.Name,
            item.Slug,
            item.Sku,
            item.Barcode,
            brandId: null,
            taxRateId: null,
            item.Description,
            unit,
            item.MinOrderQuantity,
            item.MaxOrderQuantity,
            item.PackSize,
            item.PiecesPerCarton,
            item.Price,
            isActive: false,
            item.IsFeatured,
            item.SortOrder,
            item.OutsourceId,
            now);

        if (configureNew.IsFailure)
        {
            return Result.Failure<bool>(configureNew.Error);
        }

        if (IsTakenByOther(slugOwners, slug, product.Id) || !claimedSlugs.Add(slug))
        {
            return Result.Failure<bool>(ProductErrors.SlugAlreadyExists);
        }

        if (IsTakenByOther(skuOwners, sku, product.Id) || !claimedSkus.Add(sku))
        {
            return Result.Failure<bool>(ProductErrors.SkuAlreadyExists);
        }

        productRepository.Insert(product);
        productsBySku[sku] = product;
        slugOwners[slug] = product.Id;
        skuOwners[sku] = product.Id;
        return true;
    }

    private static bool IsTakenByOther(Dictionary<string, Guid> owners, string key, Guid selfId) =>
        owners.TryGetValue(key, out Guid ownerId) && ownerId != selfId;
}
