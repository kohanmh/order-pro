using OrderPro.Modules.Pricing.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.VendorPriceHistories;
using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.SetVendorPriceActivation;

internal sealed class SetVendorPriceActivationCommandHandler(
    IVendorPriceCommandRepository vendorPriceRepository,
    IVendorPriceHistoryCommandRepository historyRepository,
    IBusinessIdempotencyStore<PricingWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<SetVendorPriceActivationCommand>
{
    public async Task<Result> Handle(SetVendorPriceActivationCommand request, CancellationToken cancellationToken)
    {
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            "vendor-prices-activation",
            request.Id,
            request.IsActive);
        Result<BusinessIdempotencyRequest> operation = PricingIdempotency.CreateRequest(request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }


        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation.Status == BusinessIdempotencyStatus.Replay ? Result.Success() : Result.Failure(PricingErrors.IdempotencyConflict);
            }

            Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, PricingErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure(rowVersion.Error);
            }

            VendorPrice? price = await vendorPriceRepository.GetByIdAsync(request.Id, token);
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
            historyRepository.Add(VendorPriceHistory.Capture(
                price,
                request.IsActive ? "activated" : "archived",
                now,
                request.ActorUserId));
            idempotency.Complete(reservation, price.Id, now);
            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            VendorPriceErrors.ConcurrencyConflict, VendorPriceErrors.VendorProductRequired, cancellationToken);


        return result;
    }
}