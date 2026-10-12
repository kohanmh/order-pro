using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Domain.Receipts;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.CreateVendorProduct;

internal sealed class CreateVendorProductCommandHandler(
    IVendorBranchRepository vendorBranchRepository,
    IVendorProductRepository vendorProductRepository,
    IPricingMutationReceiptRepository receiptRepository,
    ICatalogClient catalogClient,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVendorProductCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateVendorProductCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.VendorBranchId,
            request.ProductId,
            request.VendorSku,
            request.MinimumQuantity,
            request.IsActive);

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

        if (!await vendorBranchRepository.ExistsAsync(request.VendorBranchId, cancellationToken))
        {
            return Result.Failure<Guid>(VendorBranchErrors.NotFound(request.VendorBranchId));
        }

        Result catalogCheck = await VendorProductCatalogRules.EnsureOrderQuantityAsync(
            catalogClient,
            request.ProductId,
            request.MinimumQuantity,
            cancellationToken);

        if (catalogCheck.IsFailure)
        {
            return Result.Failure<Guid>(catalogCheck.Error);
        }

        if (await vendorProductRepository.ExistsForBranchAndProductAsync(
                request.VendorBranchId,
                request.ProductId,
                null,
                cancellationToken))
        {
            return Result.Failure<Guid>(VendorProductErrors.AlreadyExists);
        }

        Result<VendorProduct> createResult = VendorProduct.Create(
            request.VendorBranchId,
            request.ProductId,
            request.VendorSku,
            request.MinimumQuantity,
            dateTimeProvider.UtcNow);

        if (createResult.IsFailure)
        {
            return Result.Failure<Guid>(createResult.Error);
        }

        VendorProduct offer = createResult.Value;
        Result configureResult = offer.Configure(
            request.VendorBranchId,
            request.ProductId,
            request.VendorSku,
            request.MinimumQuantity,
            request.IsActive,
            dateTimeProvider.UtcNow);

        if (configureResult.IsFailure)
        {
            return Result.Failure<Guid>(configureResult.Error);
        }

        vendorProductRepository.Insert(offer);
        receiptRepository.Insert(PricingMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            offer.Id,
            dateTimeProvider.UtcNow));

        Result saveResult = await unitOfWork.SaveAsync(
            VendorProductErrors.ConcurrencyConflict,
            VendorProductErrors.AlreadyExists,
            cancellationToken);

        return saveResult.IsFailure ? Result.Failure<Guid>(saveResult.Error) : offer.Id;
    }
}
