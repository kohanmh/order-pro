using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.VendorPriceHistories;
using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.CreateVendorPrice;

internal sealed class CreateVendorPriceCommandHandler(
    IVendorProductCommandRepository vendorProductRepository,
    IVendorPriceCommandRepository vendorPriceRepository,
    IVendorPriceHistoryCommandRepository historyRepository,
    IBusinessIdempotency<PricingWriteModule> idempotency,
    ICustomerStoreAccessApi customerApi,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVendorPriceCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateVendorPriceCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<PricingWriteModule, Result<Guid>>> operation = PricingOperations.CreateVendorPrice(request);
        if (operation.IsFailure)
        {
            return Result.Failure<Guid>(operation.Error);
        }

        async Task<Result<Guid>> StageAsync(IIdempotencyReservationScope<PricingWriteModule> receipt, CancellationToken token)
        {
            Result scope = await customerApi.EnsurePricingScopeAsync(
                request.CustomerId,
                request.StoreId,
                request.UserId,
                token);

            if (scope.IsFailure)
            {
                return Result.Failure<Guid>(
                    scope.Error.Code.Contains("InvalidPricingScope", StringComparison.Ordinal)
                        ? PricingErrors.InvalidPricingScope
                        : scope.Error);
            }

            if (!await vendorProductRepository.ExistsAsync(request.VendorProductId, token))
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

            vendorPriceRepository.Add(price);
            historyRepository.Add(VendorPriceHistory.Capture(price, "created", now, request.CreatedByUserId));
            receipt.SetCompletionTime(now);
            return Result.Success(price.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            async token => await idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            VendorPriceErrors.ConcurrencyConflict, VendorPriceErrors.VendorProductRequired, cancellationToken);

        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}