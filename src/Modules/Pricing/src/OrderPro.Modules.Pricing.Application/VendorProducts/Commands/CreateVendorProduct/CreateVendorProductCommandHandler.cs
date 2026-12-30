using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.CreateVendorProduct;

internal sealed class CreateVendorProductCommandHandler(
    IVendorBranchCommandRepository vendorBranchRepository,
    IVendorProductCommandRepository vendorProductRepository,
    IBusinessIdempotencyStore<PricingWriteModule> idempotency,
    ICatalogProductDirectoryApi catalogClient,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVendorProductCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateVendorProductCommand request, CancellationToken cancellationToken)
    {
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            request.VendorBranchId,
            request.ProductId,
            request.VendorSku,
            request.MinimumQuantity,
            request.IsActive);

        Result<BusinessIdempotencyRequest> operation = PricingIdempotency.CreateRequest(request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure<Guid>(operation.Error);
        }


        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation is { Status: BusinessIdempotencyStatus.Replay, ResourceId: Guid resourceId }
                    ? Result.Success(resourceId) : Result.Failure<Guid>(PricingErrors.IdempotencyConflict);
            }

            VendorBranch? branch = await vendorBranchRepository.GetByIdAsync(request.VendorBranchId, token);
            if (branch is null)
            {
                return Result.Failure<Guid>(VendorBranchErrors.NotFound(request.VendorBranchId));
            }

            if (branch.VendorId != request.VendorId)
            {
                return Result.Failure<Guid>(VendorProductErrors.IdentifiersRequired);
            }

            Result catalogCheck = await VendorProductCatalogRules.EnsureOrderQuantityAsync(
                catalogClient,
                request.ProductId,
                branch.VendorId,
                request.MinimumQuantity,
                token);

            if (catalogCheck.IsFailure)
            {
                return Result.Failure<Guid>(catalogCheck.Error);
            }

            if (await vendorProductRepository.ExistsForBranchAndProductAsync(
                    request.VendorBranchId,
                    request.ProductId,
                    null,
                    token))
            {
                return Result.Failure<Guid>(VendorProductErrors.AlreadyExists);
            }

            Result<VendorProduct> createResult = VendorProduct.Create(
                request.VendorBranchId,
                request.VendorId,
                request.ProductId,
                request.VendorSku,
                request.MinimumQuantity,
                request.IsActive,
                dateTimeProvider.UtcNow);

            if (createResult.IsFailure)
            {
                return Result.Failure<Guid>(createResult.Error);
            }

            VendorProduct offer = createResult.Value;
            vendorProductRepository.Add(offer);
            idempotency.Complete(reservation, offer.Id, dateTimeProvider.UtcNow);
            return Result.Success(offer.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            VendorProductErrors.ConcurrencyConflict, VendorProductErrors.AlreadyExists, cancellationToken);


        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}