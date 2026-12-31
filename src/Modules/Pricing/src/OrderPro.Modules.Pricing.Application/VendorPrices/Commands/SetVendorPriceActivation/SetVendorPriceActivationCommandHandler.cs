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
    IBusinessIdempotency<PricingWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<SetVendorPriceActivationCommand>
{
    public async Task<Result> Handle(SetVendorPriceActivationCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<PricingWriteModule, Result>> operation = PricingOperations.SetVendorPriceActivation(request);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        async Task<Result> StageAsync(IIdempotencyReservationScope<PricingWriteModule> receipt, CancellationToken token)
        {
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
            receipt.SetResourceReference(price.Id);
            receipt.SetCompletionTime(now);
            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            token => idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            VendorPriceErrors.ConcurrencyConflict, VendorPriceErrors.VendorProductRequired, cancellationToken);

        return result;
    }
}