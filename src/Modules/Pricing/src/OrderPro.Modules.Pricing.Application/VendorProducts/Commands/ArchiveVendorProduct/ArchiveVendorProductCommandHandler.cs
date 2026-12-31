using OrderPro.Modules.Pricing.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ArchiveVendorProduct;

internal sealed class ArchiveVendorProductCommandHandler(
    IVendorBranchCommandRepository vendorBranchRepository,
    IVendorProductCommandRepository vendorProductRepository,
    IBusinessIdempotency<PricingWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveVendorProductCommand>
{
    public async Task<Result> Handle(ArchiveVendorProductCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<PricingWriteModule, Result>> operation = PricingOperations.ArchiveVendorProduct(request);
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

            VendorProduct? offer = await vendorProductRepository.GetByIdAsync(request.Id, token);
            if (offer is null)
            {
                return Result.Failure(VendorProductErrors.NotFound(request.Id));
            }

            VendorBranch? branch = await vendorBranchRepository.GetByIdAsync(offer.VendorBranchId, token);
            if (branch is null)
            {
                return Result.Failure(VendorBranchErrors.NotFound(offer.VendorBranchId));
            }

            vendorProductRepository.SetOriginalRowVersion(offer, rowVersion.Value);

            offer.Archive(branch.VendorId, dateTimeProvider.UtcNow);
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