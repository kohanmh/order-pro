using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Receipts;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.UpdateProduct;

internal sealed class UpdateProductCommandHandler(
    IProductRepository productRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateProductCommand>
{
    public async Task<Result> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        Guid[] categoryIds = IdentifierNormalizer.Normalize(request.CategoryIds);
        Guid[] customerCategoryIds = IdentifierNormalizer.Normalize(request.CustomerCategoryIds);
        Guid[] storeCategoryIds = IdentifierNormalizer.Normalize(request.StoreCategoryIds);

        string fingerprint = IdempotencyFingerprint.Compute(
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
            request.IsActive,
            request.IsFeatured,
            request.SortOrder,
            request.OutsourceId,
            string.Join(',', categoryIds),
            string.Join(',', customerCategoryIds),
            string.Join(',', storeCategoryIds),
            request.RowVersion);

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return Result.Success();
        }

        Result categoryGuard = ProductCategoryGuard.RequireCategoryWhenActive(request.IsActive, categoryIds.Length);
        if (categoryGuard.IsFailure)
        {
            return categoryGuard;
        }

        if (!Enum.TryParse<ProductUnit>(request.Unit, true, out ProductUnit unit) || !Enum.IsDefined(unit))
        {
            return Result.Failure(ProductErrors.InvalidUnit);
        }

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, ProductErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure(rowVersion.Error);
        }

        Product? product = await productRepository.GetForUpdateAsync(request.Id, cancellationToken);
        if (product is null)
        {
            return Result.Failure(ProductErrors.NotFound(request.Id));
        }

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
            return configureResult;
        }

        product.ReplaceCategoryMemberships(categoryIds);
        product.ReplaceAudienceRestrictions(customerCategoryIds, storeCategoryIds);

        if (await productRepository.IsSlugTakenAsync(product.Slug, product.Id, cancellationToken))
        {
            return Result.Failure(ProductErrors.SlugAlreadyExists);
        }

        receiptRepository.Insert(CatalogMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            product.Id,
            dateTimeProvider.UtcNow));

        productRepository.SetOriginalRowVersion(
            product,
            RowVersionParser.AlignWithLoaded(product.RowVersion, rowVersion.Value));

        return await unitOfWork.SaveAsync(
            ProductErrors.ConcurrencyConflict,
            ProductErrors.SlugAlreadyExists,
            cancellationToken);
    }

    private static Guid? NormalizeOptionalId(Guid? id) =>
        id is Guid value && value != Guid.Empty ? value : null;
}
