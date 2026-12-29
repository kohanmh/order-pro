using OrderPro.Modules.Catalog.Domain;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.Modules.Catalog.Application.Products.Commands;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.Activation;

internal sealed class ProductActivationCommandHandler(
    IProductRepository productRepository,
    ICatalogMutationIdempotency idempotency,
    IPricingApi pricingApi,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ProductActivationCommand>
{
    public async Task<Result> Handle(ProductActivationCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            "product-activation",
            request.Id,
            request.IsActive);

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            idempotency,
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

        Product? product = await productRepository.GetForUpdateAsync(request.Id, cancellationToken);
        if (product is null)
        {
            return Result.Failure(ProductErrors.NotFound(request.Id));
        }

        if (request.IsActive)
        {
            Result ownerAssignment = await ProductVendorValidation.EnsureActiveOwnerAsync(
                product, pricingApi, cancellationToken);
            if (ownerAssignment.IsFailure)
            {
                return ownerAssignment;
            }
        }

        Result activation = product.SetActive(request.IsActive, dateTimeProvider.UtcNow);
        if (activation.IsFailure)
        {
            return activation;
        }

        idempotency.StageCompleted(
            request.IdempotencyKey.Trim(),
            fingerprint,
            product.Id,
            dateTimeProvider.UtcNow);

        return await unitOfWork.SaveAsync(
            ProductErrors.ConcurrencyConflict,
            CatalogErrors.IdempotencyConflict,
            cancellationToken);
    }
}
