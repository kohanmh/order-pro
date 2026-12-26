using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.PricingMutationReceipts;
using OrderPro.Modules.Pricing.Domain.VendorPriceHistories;
using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.CreateVendorPrice;

internal sealed class CreateVendorPriceCommandHandler(
    IVendorProductRepository vendorProductRepository,
    IVendorPriceRepository vendorPriceRepository,
    IVendorPriceHistoryRepository historyRepository,
    IPricingMutationReceiptRepository receiptRepository,
    ICustomerStoreAccessApi customerApi,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVendorPriceCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateVendorPriceCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.VendorProductId,
            request.CustomerId,
            request.StoreId,
            request.MinimumQuantity,
            request.Price,
            request.UnitCost,
            request.ValidFromUtc,
            request.ValidUntilUtc,
            request.IsActive,
            request.CreatedByUserId);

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

        Result scope = await customerApi.EnsurePricingScopeAsync(
            request.CustomerId,
            request.StoreId,
            request.UserId,
            cancellationToken);

        if (scope.IsFailure)
        {
            return Result.Failure<Guid>(
                scope.Error.Code.Contains("InvalidPricingScope", StringComparison.Ordinal)
                    ? PricingErrors.InvalidPricingScope
                    : scope.Error);
        }

        if (!await vendorProductRepository.ExistsAsync(request.VendorProductId, cancellationToken))
        {
            return Result.Failure<Guid>(VendorProductErrors.NotFound(request.VendorProductId));
        }

        DateTime now = dateTimeProvider.UtcNow;
        Result<VendorPrice> createResult = VendorPrice.Create(
            request.VendorProductId,
            request.CustomerId,
            request.StoreId,
            request.MinimumQuantity,
            request.Price,
            request.UnitCost,
            request.ValidFromUtc,
            request.ValidUntilUtc,
            now,
            request.CreatedByUserId);

        if (createResult.IsFailure)
        {
            return Result.Failure<Guid>(createResult.Error);
        }

        VendorPrice price = createResult.Value;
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
            return Result.Failure<Guid>(configureResult.Error);
        }

        vendorPriceRepository.Insert(price);
        historyRepository.Insert(VendorPriceHistory.Capture(price, "created", now, request.CreatedByUserId));
        receiptRepository.Insert(PricingMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            price.Id,
            now));

        Result saveResult = await unitOfWork.SaveAsync(
            VendorPriceErrors.ConcurrencyConflict,
            VendorPriceErrors.VendorProductRequired,
            cancellationToken);

        return saveResult.IsFailure ? Result.Failure<Guid>(saveResult.Error) : price.Id;
    }
}
