using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.Receipts;
using OrderPro.Modules.Pricing.Domain.VendorPrices;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.ArchiveVendorPrice;

internal sealed class ArchiveVendorPriceCommandHandler(
    IVendorPriceRepository vendorPriceRepository,
    IPricingMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveVendorPriceCommand>
{
    public async Task<Result> Handle(ArchiveVendorPriceCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("vendor-prices", request.Id);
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

        VendorPrice? price = await vendorPriceRepository.GetAsync(request.Id, cancellationToken);
        if (price is null)
        {
            return Result.Failure(VendorPriceErrors.NotFound(request.Id));
        }

        vendorPriceRepository.SetOriginalRowVersion(price, rowVersion.Value);
        price.Deactivate();
        receiptRepository.Insert(PricingMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            price.Id,
            dateTimeProvider.UtcNow));

        return await unitOfWork.SaveAsync(
            VendorPriceErrors.ConcurrencyConflict,
            VendorPriceErrors.VendorProductRequired,
            cancellationToken);
    }
}
