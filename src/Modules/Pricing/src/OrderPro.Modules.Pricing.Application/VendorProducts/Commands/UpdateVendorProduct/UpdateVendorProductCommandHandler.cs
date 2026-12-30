using OrderPro.Modules.Pricing.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.UpdateVendorProduct;

internal sealed class UpdateVendorProductCommandHandler(
    IVendorBranchCommandRepository vendorBranchRepository,
    IVendorProductCommandRepository vendorProductRepository,
    IBusinessIdempotencyStore<PricingWriteModule> idempotency,
    ICatalogProductDirectoryApi catalogClient,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVendorProductCommand>
{
    public async Task<Result> Handle(UpdateVendorProductCommand request, CancellationToken cancellationToken)
    {
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            request.Id,
            request.VendorBranchId,
            request.ProductId,
            request.VendorSku,
            request.MinimumQuantity,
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

            VendorBranch? branch = await vendorBranchRepository.GetByIdAsync(request.VendorBranchId, token);
            if (branch is null)
            {
                return Result.Failure(VendorBranchErrors.NotFound(request.VendorBranchId));
            }

            Result catalogCheck = await VendorProductCatalogRules.EnsureOrderQuantityAsync(
                catalogClient,
                request.ProductId,
                branch.VendorId,
                request.MinimumQuantity,
                token);

            if (catalogCheck.IsFailure)
            {
                return Result.Failure(catalogCheck.Error);
            }

            VendorProduct? offer = await vendorProductRepository.GetByIdAsync(request.Id, token);
            if (offer is null)
            {
                return Result.Failure(VendorProductErrors.NotFound(request.Id));
            }

            if (await vendorProductRepository.ExistsForBranchAndProductAsync(
                    request.VendorBranchId,
                    request.ProductId,
                    offer.Id,
                    token))
            {
                return Result.Failure(VendorProductErrors.AlreadyExists);
            }

            vendorProductRepository.SetOriginalRowVersion(offer, rowVersion.Value);
            Result configureResult = offer.Configure(
                request.VendorBranchId,
                branch.VendorId,
                request.ProductId,
                request.VendorSku,
                request.MinimumQuantity,
                request.IsActive,
                dateTimeProvider.UtcNow);

            if (configureResult.IsFailure)
            {
                return Result.Failure(configureResult.Error);
            }
            idempotency.Complete(reservation, offer.Id, dateTimeProvider.UtcNow);
            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            VendorProductErrors.ConcurrencyConflict, VendorProductErrors.AlreadyExists, cancellationToken);


        return result;
    }
}