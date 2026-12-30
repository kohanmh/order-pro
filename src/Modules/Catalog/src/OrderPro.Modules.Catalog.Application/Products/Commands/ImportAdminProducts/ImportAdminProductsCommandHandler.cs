using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.ImportAdminProducts;

internal sealed class ImportAdminProductsCommandHandler(
    IProductCommandRepository productRepository,
    IBrandCommandRepository brandRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ImportAdminProductsCommand>
{
    public async Task<Result> Handle(ImportAdminProductsCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = CatalogIdempotency.Fingerprint(nameof(ImportAdminProductsCommandHandler), "product-import", request.Csv);
        Result<BusinessIdempotencyRequest> operation = CatalogIdempotency.CreateRequest(actor.GetActor(), request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation is { Status: BusinessIdempotencyStatus.Replay, ResourceId: not null }
                    ? Result.Success()
                    : Result.Failure(CatalogErrors.IdempotencyConflict);
            }

            ProductImportRead read = ProductImportSheet.Read(request.Csv);
            if (read.Issues.Count > 0)
            {
                return Result.Failure(ProductErrors.ImportRejected(ProductImportSheet.Format(read.Issues)));
            }

            if (read.Rows.Count == 0)
            {
                return Result.Failure(ProductErrors.ImportRejected("missing_column|name"));
            }

            var brands = new Dictionary<string, Guid?>(StringComparer.Ordinal);
            var pending = new List<Product>();
            var slugsInFile = new HashSet<string>(StringComparer.Ordinal);
            List<string> issues = [];
            Guid resourceId = Guid.Empty;
            DateTime now = dateTimeProvider.UtcNow;

            foreach (ProductImportRow row in read.Rows)
            {
                string sku = row.Sku.Trim().ToUpperInvariant();
                string slug = row.Slug.Trim().ToLowerInvariant();
                if (!slugsInFile.Add(slug))
                {
                    issues.Add($"slug_taken|{row.RowNumber}|slug");
                    continue;
                }
                Product? existing = await productRepository.GetBySkuAsync(sku, token);
                bool isActive = row.IsActiveRaw is null
                    ? existing?.IsActive ?? true
                    : IsChecked(row.IsActiveRaw);
                int categoryCount = existing?.CategoryMemberships.Count ?? 0;
                Result categoryGuard = ProductCategoryGuard.RequireCategoryWhenActive(isActive, categoryCount);
                if (categoryGuard.IsFailure)
                {
                    issues.Add($"active_without_category|{row.RowNumber}|is_active");
                    continue;
                }

                Guid? brandId = await ResolveBrandAsync(row.BrandName, brands, token);
                Product product;
                if (existing is null)
                {
                    if (await productRepository.IsSlugTakenAsync(slug, null, token))
                    {
                        issues.Add($"slug_taken|{row.RowNumber}|slug");
                        continue;
                    }

                    Result<Product> created = Product.Create(
                        row.Name,
                        row.Slug,
                        sku,
                        row.Unit,
                        row.MinOrderQuantity,
                        row.MaxOrderQuantity,
                        row.PackSize,
                        row.PiecesPerCarton,
                        row.Price,
                        now);
                    if (created.IsFailure)
                    {
                        issues.Add($"invalid_row|{row.RowNumber}|{created.Error.Code}");
                        continue;
                    }

                    product = created.Value;
                    pending.Add(product);
                    if (resourceId == Guid.Empty)
                    {
                        resourceId = product.Id;
                    }
                }
                else
                {
                    if (await productRepository.IsSlugTakenAsync(slug, existing.Id, token))
                    {
                        issues.Add($"slug_taken|{row.RowNumber}|slug");
                        continue;
                    }

                    product = existing;
                    if (resourceId == Guid.Empty)
                    {
                        resourceId = existing.Id;
                    }
                }

                Result configured = product.Configure(
                    row.Name,
                    row.Slug,
                    row.Sku,
                    row.Barcode,
                    brandId,
                    product.TaxRateId,
                    row.Description,
                    row.Unit,
                    row.MinOrderQuantity,
                    row.MaxOrderQuantity,
                    row.PackSize,
                    row.PiecesPerCarton,
                    row.Price,
                    isActive,
                    row.IsFeatured,
                    row.SortOrder,
                    product.OutsourceId,
                    now);
                if (configured.IsFailure)
                {
                    issues.Add($"invalid_row|{row.RowNumber}|{configured.Error.Code}");
                }
            }

            if (issues.Count > 0)
            {
                return Result.Failure(ProductErrors.ImportRejected(ProductImportSheet.Format(issues)));
            }

            foreach (Product product in pending)
            {
                productRepository.Add(product);
            }

            idempotency.Complete(reservation, resourceId, now);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            ProductErrors.ConcurrencyConflict, ProductErrors.SlugAlreadyExists, cancellationToken);

        return result;
    }

    private async Task<Guid?> ResolveBrandAsync(
        string? brandName,
        Dictionary<string, Guid?> cache,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(brandName))
        {
            return null;
        }

        string key = brandName.Trim();
        if (cache.TryGetValue(key, out Guid? cached))
        {
            return cached;
        }

        Brand? brand = await brandRepository.GetByNameAsync(key, cancellationToken);
        Guid? id = brand?.Id;
        cache[key] = id;
        return id;
    }

    private static bool IsChecked(string raw)
    {
        string value = raw.Trim().ToLowerInvariant();
        return value is "1" or "true" or "t" or "yes" or "y";
    }
}
