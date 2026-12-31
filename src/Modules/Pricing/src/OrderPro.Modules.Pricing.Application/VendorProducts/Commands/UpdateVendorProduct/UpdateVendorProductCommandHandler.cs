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
    IBusinessIdempotency<PricingWriteModule> idempotency,
    ICatalogProductDirectoryApi catalogClient,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVendorProductCommand>
{
    public async Task<Result> Handle(UpdateVendorProductCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<PricingWriteModule, Result>> operation = PricingOperations.UpdateVendorProduct(request);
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
            receipt.SetResourceReference(offer.Id);
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);
            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            token => idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            VendorProductErrors.ConcurrencyConflict, VendorProductErrors.AlreadyExists, cancellationToken);

        return result;
    }
}