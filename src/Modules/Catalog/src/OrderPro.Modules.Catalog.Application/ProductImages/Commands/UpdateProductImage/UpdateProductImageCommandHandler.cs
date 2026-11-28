using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.UpdateProductImage;

internal sealed class UpdateProductImageCommandHandler(
    IProductImageRepository productImageRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateProductImageCommand>
{
    public async Task<Result> Handle(UpdateProductImageCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.ProductId,
            request.Id,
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
        if (image is null || image.ProductId != request.ProductId)
        {
            return Result.Failure(ProductImageErrors.NotFound(request.Id));
        }

        productImageRepository.SetOriginalRowVersion(image, rowVersion.Value);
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
