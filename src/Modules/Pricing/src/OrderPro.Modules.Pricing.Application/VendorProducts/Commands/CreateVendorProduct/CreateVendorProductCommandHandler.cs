using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Domain.Receipts;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorProducts;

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

        VendorBranch? branch = await vendorBranchRepository.GetAsync(request.VendorBranchId, cancellationToken);
        if (branch is null)
        {
            return Result.Failure<Guid>(VendorBranchErrors.NotFound(request.VendorBranchId));
        }

        if (branch.VendorId != request.VendorId)
        {
            return Result.Failure<Guid>(VendorProductErrors.IdentifiersRequired);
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
            request.VendorId,
            request.ProductId,
            request.VendorSku,
            request.MinimumQuantity,
            request.IsActive,
            dateTimeProvider.UtcNow);

        if (createResult.IsFailure)
        {
            return Result.Failure<Guid>(createResult.Error);
        }

        VendorProduct offer = createResult.Value;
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
