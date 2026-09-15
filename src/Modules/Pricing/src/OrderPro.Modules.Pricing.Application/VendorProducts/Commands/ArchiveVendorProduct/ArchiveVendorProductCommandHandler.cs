using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.Receipts;
using OrderPro.Modules.Pricing.Domain.VendorProducts;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ArchiveVendorProduct;

internal sealed class ArchiveVendorProductCommandHandler(
    IVendorProductRepository vendorProductRepository,
    IPricingMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveVendorProductCommand>
{
    public async Task<Result> Handle(ArchiveVendorProductCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("vendor-products", request.Id);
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

        VendorProduct? offer = await vendorProductRepository.GetAsync(request.Id, cancellationToken);
        if (offer is null)
        {
            return Result.Failure(VendorProductErrors.NotFound(request.Id));
        }

        vendorProductRepository.SetOriginalRowVersion(offer, rowVersion.Value);
        offer.Archive();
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
