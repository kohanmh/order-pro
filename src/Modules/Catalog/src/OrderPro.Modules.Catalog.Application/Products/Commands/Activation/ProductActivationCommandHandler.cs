using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Receipts;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.Activation;

internal sealed class ProductActivationCommandHandler(
    IProductRepository productRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ProductActivationCommand>
{
    public async Task<Result> Handle(ProductActivationCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            "product-activation",
            request.Id,
            request.IsActive,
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

        Result activation = product.SetActive(request.IsActive, dateTimeProvider.UtcNow);
        if (activation.IsFailure)
        {
            return activation;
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
            CatalogErrors.IdempotencyConflict,
            cancellationToken);
    }
}
