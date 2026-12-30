using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.Modules.Catalog.Application.Products.Commands;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.ImportProducts;

internal sealed class ImportProductsCommandHandler(
    IProductCommandRepository productRepository,
    IPricingQueryApi pricingApi,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ImportProductsCommand, ImportProductsResult>
{
    private const int SaveChunkSize = 200;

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
        var claimedSkus = new HashSet<string>(StringComparer.Ordinal);
        var claimedSlugs = new HashSet<string>(StringComparer.Ordinal);

        for (int offset = 0; offset < items.Count; offset += SaveChunkSize)
        {
            int length = Math.Min(SaveChunkSize, items.Count - offset);
            await ProcessChunkAsync(
                items,
                offset,
                length,
                results,
                claimedSkus,
                claimedSlugs,
                now,
                cancellationToken);
        }

        return new ImportProductsResult(results);
    }

    private async Task ProcessChunkAsync(
        IReadOnlyList<ImportProductItem> items,
        int offset,
        int length,
        ImportProductItemResult[] results,
        HashSet<string> claimedSkus,
        HashSet<string> claimedSlugs,
        DateTime now,
        CancellationToken cancellationToken)
    {
        List<ImportProductItem> chunk = [];
        List<int> chunkIndexes = [];
        for (int i = 0; i < length; i++)
        {
            int index = offset + i;
            chunk.Add(items[index]);
            chunkIndexes.Add(index);
        }

        string[] skus =
        [
            .. chunk
                .Select(item => item.Sku.Trim().ToUpperInvariant())
                .Where(sku => sku.Length > 0)
                .Distinct(StringComparer.Ordinal)
        ];

        var productsBySku = (await productRepository.GetBySkusForUpdateAsync(skus, cancellationToken))
            .GroupBy(x => x.Sku, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        Guid[] existingProductIds =
        [
            .. chunk.Where(item => item.Action != ImportProductActions.Archive)
                .Select(item => productsBySku.GetValueOrDefault(item.Sku.Trim().ToUpperInvariant()))
                .Where(product => product is not null)
                .Select(product => product!.Id)
                .Distinct()
        ];
        var activeOwners = (await pricingApi.GetActiveVendorOwnersAsync(
                existingProductIds, cancellationToken))
            .GroupBy(owner => owner.ProductId)
            .ToDictionary(group => group.Key, group => group.Select(owner => owner.VendorId).ToHashSet());

        Guid[] requestedVendorIds =
        [
            .. chunk.Where(item => item.Action != ImportProductActions.Archive)
                .Select(item => item.VendorId ??
                    productsBySku.GetValueOrDefault(item.Sku.Trim().ToUpperInvariant())?.VendorID)
                .Concat(activeOwners.Values.SelectMany(owners => owners).Select(id => (Guid?)id))
                .OfType<Guid>()
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        var activeVendorIds = (await pricingApi.GetActiveVendorIdsAsync(
            requestedVendorIds, cancellationToken)).ToHashSet();

        var slugOwners = new Dictionary<string, Guid>(
            await productRepository.GetSlugOwnersAsync(
                [
                    .. chunk
                        .Where(item => item.Action != ImportProductActions.Archive)
                        .Select(item => item.Slug.Trim().ToLowerInvariant())
                        .Where(slug => slug.Length > 0)
                        .Distinct(StringComparer.Ordinal)
                ],
                cancellationToken),
            StringComparer.Ordinal);

        var skuOwners = new Dictionary<string, Guid>(
            await productRepository.GetSkuOwnersAsync(skus, cancellationToken),
            StringComparer.Ordinal);

        var writtenIndexes = new List<int>();
        var newlyClaimedSkus = new List<string>();
        var newlyClaimedSlugs = new List<string>();

        for (int i = 0; i < chunk.Count; i++)
        {
            int index = chunkIndexes[i];
            ImportProductItem item = chunk[i];
            int skusBefore = claimedSkus.Count;
            int slugsBefore = claimedSlugs.Count;

            Result<bool> apply = item.Action == ImportProductActions.Archive
                ? ApplyArchive(item, productsBySku, now)
                : ApplyUpsert(item, productsBySku, activeOwners, activeVendorIds, slugOwners, skuOwners, claimedSlugs, claimedSkus, now);

            if (apply.IsFailure)
            {
                results[index] = new ImportProductItemResult(item.Id, false, apply.Error.Code);
                continue;
            }

            results[index] = new ImportProductItemResult(item.Id, true);
            if (!apply.Value)
            {
                continue;
            }

            writtenIndexes.Add(index);
            if (claimedSkus.Count > skusBefore)
            {
                string sku = item.Sku.Trim().ToUpperInvariant();
                if (sku.Length > 0)
                {
                    newlyClaimedSkus.Add(sku);
                }
            }

            if (claimedSlugs.Count > slugsBefore)
            {
                string slug = item.Slug.Trim().ToLowerInvariant();
                if (slug.Length > 0)
                {
                    newlyClaimedSlugs.Add(slug);
                }
            }
        }

        if (writtenIndexes.Count == 0)
        {
            return;
        }

        Result saveResult = await unitOfWork.SaveAsync(
            ProductErrors.ConcurrencyConflict,
            ProductErrors.SlugAlreadyExists,
            cancellationToken);

        if (saveResult.IsSuccess)
        {
            unitOfWork.ClearChanges();
            return;
        }

        foreach (string sku in newlyClaimedSkus)
        {
            claimedSkus.Remove(sku);
        }

        foreach (string slug in newlyClaimedSlugs)
        {
            claimedSlugs.Remove(slug);
        }

        foreach (int index in writtenIndexes)
        {
            results[index] = new ImportProductItemResult(
                items[index].Id,
                false,
                saveResult.Error.Code);
        }

        unitOfWork.ClearChanges();
    }

    private Result<bool> ApplyArchive(
        ImportProductItem item,
        Dictionary<string, Product> productsBySku,
        DateTime now)
    {
        string sku = item.Sku.Trim().ToUpperInvariant();
        if (sku.Length == 0 || !productsBySku.TryGetValue(sku, out Product? product))
        {
            return false;
        }

        productRepository.SetOriginalRowVersion(product, product.RowVersion);
        product.Archive(now);
        return true;
    }

    private Result<bool> ApplyUpsert(
        ImportProductItem item,
        Dictionary<string, Product> productsBySku,
        Dictionary<Guid, HashSet<Guid>> activeOwners,
        HashSet<Guid> activeVendorIds,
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
            activeOwners.TryGetValue(existing.Id, out HashSet<Guid>? offerVendors);
            Result<Guid> vendorId = ProductVendorValidation.Resolve(
                existing.VendorID,
                item.VendorId,
                offerVendors ?? [],
                activeVendorIds);
            if (vendorId.IsFailure)
            {
                return Result.Failure<bool>(vendorId.Error);
            }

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

            Result assigned = existing.AssignVendorIfMissing(vendorId.Value);
            if (assigned.IsFailure)
            {
                return Result.Failure<bool>(assigned.Error);
            }

            productRepository.SetOriginalRowVersion(existing, existing.RowVersion);
            slugOwners[slug] = existing.Id;
            return true;
        }

        if (item.VendorId is null || item.VendorId == Guid.Empty)
        {
            return Result.Failure<bool>(item.VendorId is null
                ? ProductErrors.VendorRequired
                : ProductErrors.InvalidVendorId);
        }

        if (!activeVendorIds.Contains(item.VendorId.Value))
        {
            return Result.Failure<bool>(ProductErrors.VendorUnavailable);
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
            now,
            item.VendorId);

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

        productRepository.Add(product);
        productsBySku[sku] = product;
        slugOwners[slug] = product.Id;
        skuOwners[sku] = product.Id;
        return true;
    }

    private static bool IsTakenByOther(Dictionary<string, Guid> owners, string key, Guid selfId) =>
        owners.TryGetValue(key, out Guid ownerId) && ownerId != selfId;
}
