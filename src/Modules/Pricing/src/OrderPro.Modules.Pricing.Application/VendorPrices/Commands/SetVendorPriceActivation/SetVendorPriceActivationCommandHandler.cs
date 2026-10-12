using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.Receipts;
using OrderPro.Modules.Pricing.Domain.VendorPrices;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.SetVendorPriceActivation;

internal sealed class SetVendorPriceActivationCommandHandler(
    IVendorPriceRepository vendorPriceRepository,
    IVendorPriceHistoryRepository historyRepository,
    IPricingMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<SetVendorPriceActivationCommand>
{
    public async Task<Result> Handle(SetVendorPriceActivationCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            "vendor-prices-activation",
            request.Id,
            request.IsActive);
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
        Result activation = price.SetActive(request.IsActive);
        if (activation.IsFailure)
        {
            return activation;
        }

        DateTime now = dateTimeProvider.UtcNow;
        historyRepository.Insert(VendorPriceHistory.Capture(
            price,
            request.IsActive ? "activated" : "archived",
            now,
            request.ActorUserId));
        receiptRepository.Insert(PricingMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            price.Id,
            now));

        return await unitOfWork.SaveAsync(
            VendorPriceErrors.ConcurrencyConflict,
            VendorPriceErrors.VendorProductRequired,
            cancellationToken);
    }
}
