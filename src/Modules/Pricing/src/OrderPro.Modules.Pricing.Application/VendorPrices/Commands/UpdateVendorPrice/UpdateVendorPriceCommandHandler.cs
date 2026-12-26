using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.PricingMutationReceipts;
using OrderPro.Modules.Pricing.Domain.VendorPriceHistories;
using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.UpdateVendorPrice;

internal sealed class UpdateVendorPriceCommandHandler(
    IVendorProductRepository vendorProductRepository,
    IVendorPriceRepository vendorPriceRepository,
    IVendorPriceHistoryRepository historyRepository,
    IPricingMutationReceiptRepository receiptRepository,
    ICustomerStoreAccessApi customerApi,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVendorPriceCommand>
{
    public async Task<Result> Handle(UpdateVendorPriceCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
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

        Result scope = await customerApi.EnsurePricingScopeAsync(
            request.CustomerId,
            request.StoreId,
            request.UserId,
            cancellationToken);

        if (scope.IsFailure)
        {
            return Result.Failure(
                scope.Error.Code.Contains("InvalidPricingScope", StringComparison.Ordinal)
                    ? PricingErrors.InvalidPricingScope
                    : scope.Error);
        }

        if (!await vendorProductRepository.ExistsAsync(request.VendorProductId, cancellationToken))
        {
            return Result.Failure(VendorProductErrors.NotFound(request.VendorProductId));
        }

        VendorPrice? price = await vendorPriceRepository.GetAsync(request.Id, cancellationToken);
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
        historyRepository.Insert(VendorPriceHistory.Capture(price, "updated", now, request.ActorUserId));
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
