using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.VendorPriceHistories;
using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.UpdateVendorPrice;

internal sealed class UpdateVendorPriceCommandHandler(
    IVendorProductCommandRepository vendorProductRepository,
    IVendorPriceCommandRepository vendorPriceRepository,
    IVendorPriceHistoryCommandRepository historyRepository,
    IBusinessIdempotencyStore<PricingWriteModule> idempotency,
    ICustomerStoreAccessApi customerApi,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVendorPriceCommand>
{
    public async Task<Result> Handle(UpdateVendorPriceCommand request, CancellationToken cancellationToken)
    {
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            request.Id,
            request.VendorProductId,
            request.CustomerId,
            request.StoreId,
            request.MinimumQuantity,
            request.Price,
            request.UnitCost,
            request.ValidFromUtc,
            request.ValidUntilUtc,
            request.IsActive,
            request.RowVersion);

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

            Result scope = await customerApi.EnsurePricingScopeAsync(
                request.CustomerId,
                request.StoreId,
                request.UserId,
                token);

            if (scope.IsFailure)
            {
                return Result.Failure(
                    scope.Error.Code.Contains("InvalidPricingScope", StringComparison.Ordinal)
                        ? PricingErrors.InvalidPricingScope
                        : scope.Error);
            }

            if (!await vendorProductRepository.ExistsAsync(request.VendorProductId, token))
            {
                return Result.Failure(VendorProductErrors.NotFound(request.VendorProductId));
            }

            VendorPrice? price = await vendorPriceRepository.GetByIdAsync(request.Id, token);
            if (price is null)
            {
                return Result.Failure(VendorPriceErrors.NotFound(request.Id));
            }

            vendorPriceRepository.SetOriginalRowVersion(price, rowVersion.Value);
            Result configureResult = price.Configure(
                request.VendorProductId,
                request.CustomerId,
                request.StoreId,
                request.MinimumQuantity,
                request.Price,
                request.UnitCost,
                request.ValidFromUtc,
                request.ValidUntilUtc,
                request.IsActive);

            if (configureResult.IsFailure)
            {
                return Result.Failure(configureResult.Error);
            }

            DateTime now = dateTimeProvider.UtcNow;
            historyRepository.Add(VendorPriceHistory.Capture(price, "updated", now, request.ActorUserId));
            idempotency.Complete(reservation, price.Id, now);
            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            VendorPriceErrors.ConcurrencyConflict, VendorPriceErrors.VendorProductRequired, cancellationToken);


        return result;
    }
}