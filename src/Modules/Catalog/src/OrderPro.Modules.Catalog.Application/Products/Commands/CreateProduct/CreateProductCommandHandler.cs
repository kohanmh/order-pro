using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Upload;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.CreateProduct;

internal sealed class CreateProductCommandHandler(
    IProductRepository productRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IStorageProvider storage,
    IPricingApi pricingApi,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateProductCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        Guid[] categoryIds = IdentifierNormalizer.Normalize(request.CategoryIds);
        Guid[] customerCategoryIds = IdentifierNormalizer.Normalize(request.CustomerCategoryIds);
        Guid[] storeCategoryIds = IdentifierNormalizer.Normalize(request.StoreCategoryIds);
        IReadOnlyList<CreateProductImageItem> images = request.Images ?? [];

        string fingerprint = IdempotencyFingerprint.Compute(
            request.Name,
            request.Slug,
            request.Sku,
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
            request.VendorId,
            string.Join(',', categoryIds),
            string.Join(',', customerCategoryIds),
            string.Join(',', storeCategoryIds),
            string.Join('|', images.Select(item =>
                $"{item.ImagePath}:{item.AltText}:{item.IsPrimary}:{item.Priority}")));

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure<Guid>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return replay.ResourceId;
        }

        if (request.VendorId is null || request.VendorId == Guid.Empty)
        {
            return Result.Failure<Guid>(request.VendorId is null
                ? ProductErrors.VendorRequired
                : ProductErrors.InvalidVendorId);
        }

        IReadOnlyList<Guid> activeVendors = await pricingApi.GetActiveVendorIdsAsync(
            [request.VendorId.Value], cancellationToken);
        if (!activeVendors.Contains(request.VendorId.Value))
        {
            return Result.Failure<Guid>(ProductErrors.VendorUnavailable);
        }

        if (!ProductUnitParser.TryParse(request.Unit, out ProductUnit unit))
        {
            return Result.Failure<Guid>(ProductErrors.InvalidUnit);
        }

        Result<Product> createResult = Product.Create(
            request.Name,
            request.Slug,
            request.Sku,
            unit,
            request.MinOrderQuantity,
            request.MaxOrderQuantity,
            request.PackSize,
            request.PiecesPerCarton,
            request.Price,
            dateTimeProvider.UtcNow,
            request.VendorId);

        if (createResult.IsFailure)
        {
            return Result.Failure<Guid>(createResult.Error);
        }

        Product product = createResult.Value;
        product.ReplaceCategoryMemberships(categoryIds);
        product.ReplaceAudienceRestrictions(customerCategoryIds, storeCategoryIds);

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
            isActive: true,
            request.IsFeatured,
            request.SortOrder,
            request.OutsourceId,
            dateTimeProvider.UtcNow);

        if (configureResult.IsFailure)
        {
            return Result.Failure<Guid>(configureResult.Error);
        }

        if (await productRepository.IsSlugTakenAsync(product.Slug, null, cancellationToken))
        {
            return Result.Failure<Guid>(ProductErrors.SlugAlreadyExists);
        }

        if (await productRepository.IsSkuTakenAsync(product.Sku, null, cancellationToken))
        {
            return Result.Failure<Guid>(ProductErrors.SkuAlreadyExists);
        }

        List<string> tempSources = [];
        foreach (CreateProductImageItem item in images)
        {
            Result<CatalogImagePlan> imagePlan = await CatalogImagePlanner.PlanAsync(
                storage,
                item.ImagePath,
                StorageFolderKeys.Product,
                cancellationToken);
            if (imagePlan.IsFailure)
            {
                return Result.Failure<Guid>(imagePlan.Error);
            }

            if (string.IsNullOrWhiteSpace(imagePlan.Value.LogicalPath))
            {
                return Result.Failure<Guid>(ProductImageErrors.InvalidImagePath);
            }

            Result addImage = product.AddImage(
                imagePlan.Value.LogicalPath,
                item.AltText,
                item.IsPrimary,
                item.Priority);
            if (addImage.IsFailure)
            {
                return Result.Failure<Guid>(addImage.Error);
            }

            if (imagePlan.Value.TempSource is not null)
            {
                tempSources.Add(imagePlan.Value.TempSource);
            }
        }

        productRepository.Insert(product);
        receiptRepository.Insert(CatalogMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            product.Id,
            dateTimeProvider.UtcNow));

        Result saveResult = await unitOfWork.SaveAsync(
            ProductErrors.ConcurrencyConflict,
            ProductErrors.SlugAlreadyExists,
            cancellationToken);

        if (saveResult.IsFailure)
        {
            return Result.Failure<Guid>(saveResult.Error);
        }

        foreach (string tempSource in tempSources)
        {
            await storage.MoveAsync(tempSource, StorageFolderKeys.Product, cancellationToken);
        }

        return product.Id;
    }

    private static Guid? NormalizeOptionalId(Guid? id) =>
        id is Guid value && value != Guid.Empty ? value : null;
}
