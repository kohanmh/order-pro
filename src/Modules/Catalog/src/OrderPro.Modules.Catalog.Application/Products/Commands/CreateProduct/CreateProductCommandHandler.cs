using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Receipts;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.CreateProduct;

internal sealed class CreateProductCommandHandler(
    IProductRepository productRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateProductCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        Guid[] categoryIds = IdentifierNormalizer.Normalize(request.CategoryIds);
        Guid[] customerCategoryIds = IdentifierNormalizer.Normalize(request.CustomerCategoryIds);
        Guid[] storeCategoryIds = IdentifierNormalizer.Normalize(request.StoreCategoryIds);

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
            request.IsActive,
            request.IsFeatured,
            request.SortOrder,
            request.OutsourceId,
            string.Join(',', categoryIds),
            string.Join(',', customerCategoryIds),
            string.Join(',', storeCategoryIds));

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

        Result categoryGuard = ProductCategoryGuard.RequireCategoryWhenActive(request.IsActive, categoryIds.Length);
        if (categoryGuard.IsFailure)
        {
            return Result.Failure<Guid>(categoryGuard.Error);
        }

        if (!Enum.TryParse<ProductUnit>(request.Unit, true, out ProductUnit unit) || !Enum.IsDefined(unit))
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
            dateTimeProvider.UtcNow);

        if (createResult.IsFailure)
        {
            return Result.Failure<Guid>(createResult.Error);
        }

        Product product = createResult.Value;
        Result configureResult = product.Configure(
            request.Name,
            request.Slug,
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
            request.IsActive,
            request.IsFeatured,
            request.SortOrder,
            request.OutsourceId,
            dateTimeProvider.UtcNow);

        if (configureResult.IsFailure)
        {
            return Result.Failure<Guid>(configureResult.Error);
        }

        product.ReplaceCategoryMemberships(categoryIds);
        product.ReplaceAudienceRestrictions(customerCategoryIds, storeCategoryIds);

        if (await productRepository.IsSlugTakenAsync(product.Slug, null, cancellationToken))
        {
            return Result.Failure<Guid>(ProductErrors.SlugAlreadyExists);
        }

        if (await productRepository.IsSkuTakenAsync(product.Sku, null, cancellationToken))
        {
            return Result.Failure<Guid>(ProductErrors.SkuAlreadyExists);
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

        return saveResult.IsFailure ? Result.Failure<Guid>(saveResult.Error) : product.Id;
    }

    private static Guid? NormalizeOptionalId(Guid? id) =>
        id is Guid value && value != Guid.Empty ? value : null;
}
