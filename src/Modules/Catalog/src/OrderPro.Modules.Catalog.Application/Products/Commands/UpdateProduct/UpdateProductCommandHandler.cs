using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Upload;
using OrderPro.Modules.Catalog.Application.Products.Commands;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.UpdateProduct;

internal sealed class UpdateProductCommandHandler(
    IProductCommandRepository productRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IStorageProvider storage,
    IPricingQueryApi pricingApi,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateProductCommand>
{
    public async Task<Result> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        Guid[] categoryIds = IdentifierNormalizer.Normalize(request.CategoryIds);
        Guid[] customerCategoryIds = IdentifierNormalizer.Normalize(request.CustomerCategoryIds);
        Guid[] storeCategoryIds = IdentifierNormalizer.Normalize(request.StoreCategoryIds);
        IReadOnlyList<UpdateProductImageItem>? images = request.Images;

        string fingerprint = CatalogIdempotency.Fingerprint(nameof(UpdateProductCommandHandler),
            request.Id,
            request.Name,
            request.Slug,
            request.Unit,
            request.Barcode,
            request.BrandId,
            request.TaxRateId,
            request.Description,
            request.MinOrderQuantity,
            request.MaxOrderQuantity,
            request.PackSize,
            request.PiecesPerCarton,
            request.Price,
            request.IsFeatured,
            request.SortOrder,
            request.OutsourceId,
            categoryIds,
            customerCategoryIds,
            storeCategoryIds,
            request.RowVersion,
            images is null
                ? string.Empty
                : images);

        Result<BusinessIdempotencyRequest> operation = CatalogIdempotency.CreateRequest(actor.GetActor(), request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        List<string> tempSources = [];

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation is { Status: BusinessIdempotencyStatus.Replay, ResourceId: not null }
                    ? Result.Success()
                    : Result.Failure(CatalogErrors.IdempotencyConflict);
            }

            if (!ProductUnitParser.TryParse(request.Unit, out ProductUnit unit))
            {
                return Result.Failure(ProductErrors.InvalidUnit);
            }

            Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, ProductErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure(rowVersion.Error);
            }

            Product? product = await productRepository.GetForUpdateAsync(request.Id, token);
            if (product is null)
            {
                return Result.Failure(ProductErrors.NotFound(request.Id));
            }

            bool keepActive = product.IsActive;
            if (keepActive)
            {
                Result owner = await ProductVendorValidation.EnsureActiveOwnerAsync(
                    product, pricingApi, token);
                if (owner.IsFailure)
                {
                    return owner;
                }
            }
            Result categoryRule = ProductCategoryGuard.RequireCategoryWhenActive(
                keepActive,
                categoryIds.Length);
            if (categoryRule.IsFailure)
            {
                return categoryRule;
            }

            productRepository.SetOriginalRowVersion(
                product,
                RowVersionParser.AlignWithLoaded(product.RowVersion, rowVersion.Value));

            productRepository.ReplaceCategoryMemberships(product, categoryIds);
            productRepository.ReplaceAudienceRestrictions(
                product,
                customerCategoryIds,
                storeCategoryIds);

            Result configureResult = product.Configure(
                request.Name,
                request.Slug,
                request.Sku,
                request.Barcode,
                NormalizeOptionalId(request.BrandId),
                NormalizeOptionalId(request.TaxRateId),
                request.Description,
                unit,
                request.MinOrderQuantity,
                request.MaxOrderQuantity,
                request.PackSize,
                request.PiecesPerCarton,
                request.Price,
                keepActive,
                request.IsFeatured,
                request.SortOrder,
                request.OutsourceId,
                dateTimeProvider.UtcNow);

            if (configureResult.IsFailure)
            {
                return configureResult;
            }

            if (await productRepository.IsSlugTakenAsync(product.Slug, product.Id, token))
            {
                return Result.Failure(ProductErrors.SlugAlreadyExists);
            }

            if (images is not null)
            {
                List<ProductImageSync> planned = [];
                foreach (UpdateProductImageItem item in images)
                {
                    Result<CatalogImagePlan> imagePlan = await CatalogImagePlanner.PlanAsync(
                        storage,
                        storage.ToRelativePath(item.ImagePath),
                        StorageFolderKeys.Product,
                        token);
                    if (imagePlan.IsFailure)
                    {
                        return Result.Failure(imagePlan.Error);
                    }

                    if (string.IsNullOrWhiteSpace(imagePlan.Value.LogicalPath))
                    {
                        return Result.Failure(ProductImageErrors.InvalidImagePath);
                    }

                    planned.Add(new ProductImageSync(
                        item.Id,
                        imagePlan.Value.LogicalPath,
                        item.AltText,
                        item.IsPrimary,
                        item.Priority));

                    if (imagePlan.Value.TempSource is not null)
                    {
                        tempSources.Add(imagePlan.Value.TempSource);
                    }
                }

                Result syncResult = product.SyncImages(planned);
                if (syncResult.IsFailure)
                {
                    return syncResult;
                }
            }

            idempotency.Complete(reservation, product.Id, dateTimeProvider.UtcNow);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            ProductErrors.ConcurrencyConflict, ProductErrors.SlugAlreadyExists, cancellationToken);

        if (result.IsFailure)
        {
            return Result.Failure(result.Error);
        }

        foreach (string tempSource in tempSources)
        {
            await storage.MoveAsync(tempSource, StorageFolderKeys.Product, cancellationToken);
        }


        return result;
    }

    private static Guid? NormalizeOptionalId(Guid? id) =>
        id is Guid value && value != Guid.Empty ? value : null;
}
