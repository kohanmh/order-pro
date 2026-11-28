using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.CreateGlobalProductImage;

internal sealed class CreateGlobalProductImageCommandHandler(
    IProductRepository productRepository,
    IProductImageRepository productImageRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateGlobalProductImageCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateGlobalProductImageCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.ProductId,
            request.ImagePath,
            request.AltText,
            request.IsPrimary,
            request.SortOrder);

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

        if (!await productRepository.ExistsAsync(request.ProductId, cancellationToken))
        {
            return Result.Failure<Guid>(ProductErrors.NotFound(request.ProductId));
        }

        var image = ProductImage.Create(
            request.ProductId,
            request.ImagePath,
            request.AltText,
            request.IsPrimary,
            request.SortOrder);

        productImageRepository.Insert(image);
        receiptRepository.Insert(CatalogMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            image.Id,
            dateTimeProvider.UtcNow));

        Result saveResult = await unitOfWork.SaveAsync(
            ProductImageErrors.ConcurrencyConflict,
            ProductImageErrors.ProductRequired,
            cancellationToken);

        return saveResult.IsFailure ? Result.Failure<Guid>(saveResult.Error) : image.Id;
    }
}
