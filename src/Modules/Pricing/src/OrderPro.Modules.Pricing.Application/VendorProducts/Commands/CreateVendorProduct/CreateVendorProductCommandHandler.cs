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
    IBusinessIdempotency<PricingWriteModule> idempotency,
    ICatalogProductDirectoryApi catalogClient,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVendorProductCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateVendorProductCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<PricingWriteModule, Result<Guid>>> operation = PricingOperations.CreateVendorProduct(request);
        if (operation.IsFailure)
        {
            return Result.Failure<Guid>(operation.Error);
        }

        async Task<Result<Guid>> StageAsync(IIdempotencyReservationScope<PricingWriteModule> receipt, CancellationToken token)
        {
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
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);
            return Result.Success(offer.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            async token => await idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            VendorProductErrors.ConcurrencyConflict, VendorProductErrors.AlreadyExists, cancellationToken);

        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}