using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.Receipts;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.UpdateVendorProduct;

internal sealed class UpdateVendorProductCommandHandler(
    IVendorBranchRepository vendorBranchRepository,
    IVendorProductRepository vendorProductRepository,
    IPricingMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVendorProductCommand>
{
    public async Task<Result> Handle(UpdateVendorProductCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
            request.VendorBranchId,
            request.ProductId,
            request.VendorSku,
            request.MinimumQuantity,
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

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, PricingErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure(rowVersion.Error);
        }

        if (!await vendorBranchRepository.ExistsAsync(request.VendorBranchId, cancellationToken))
        {
            return Result.Failure(VendorBranchErrors.NotFound(request.VendorBranchId));
        }

        VendorProduct? offer = await vendorProductRepository.GetAsync(request.Id, cancellationToken);
        if (offer is null)
        {
            return Result.Failure(VendorProductErrors.NotFound(request.Id));
        }

        vendorProductRepository.SetOriginalRowVersion(offer, rowVersion.Value);
        Result configureResult = offer.Configure(
            request.VendorSku,
            request.MinimumQuantity,
            request.IsActive,
            dateTimeProvider.UtcNow);

        if (configureResult.IsFailure)
        {
            return Result.Failure(configureResult.Error);
        }

        receiptRepository.Insert(PricingMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            offer.Id,
            dateTimeProvider.UtcNow));

        return await unitOfWork.SaveAsync(
            VendorProductErrors.ConcurrencyConflict,
            VendorProductErrors.AlreadyExists,
            cancellationToken);
    }
}
