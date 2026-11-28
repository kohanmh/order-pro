using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.UpdateGlobalProductImage;

internal sealed class UpdateGlobalProductImageCommandHandler(
    IProductRepository productRepository,
    IProductImageRepository productImageRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateGlobalProductImageCommand>
{
    public async Task<Result> Handle(UpdateGlobalProductImageCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
            request.ProductId,
            request.ImagePath,
            request.AltText,
            request.IsPrimary,
            request.SortOrder,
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

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, ProductImageErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure(rowVersion.Error);
        }

        ProductImage? image = await productImageRepository.GetAsync(request.Id, cancellationToken);
        if (image is null)
        {
            return Result.Failure(ProductImageErrors.NotFound(request.Id));
        }

        if (!await productRepository.ExistsAsync(request.ProductId, cancellationToken))
        {
            return Result.Failure(ProductErrors.NotFound(request.ProductId));
        }

        productImageRepository.SetOriginalRowVersion(image, rowVersion.Value);

        Result updateProduct = image.UpdateProduct(request.ProductId);
        if (updateProduct.IsFailure)
        {
            return updateProduct;
        }

        image.Update(request.ImagePath, request.AltText, request.IsPrimary, request.SortOrder);

        receiptRepository.Insert(CatalogMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            image.Id,
            dateTimeProvider.UtcNow));

        return await unitOfWork.SaveAsync(
            ProductImageErrors.ConcurrencyConflict,
            ProductImageErrors.ProductRequired,
            cancellationToken);
    }
}
