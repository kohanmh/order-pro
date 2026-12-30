using OrderPro.Modules.Pricing.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Commands.ArchiveVendorBranch;

internal sealed class ArchiveVendorBranchCommandHandler(
    IVendorBranchCommandRepository vendorBranchRepository,
    IBusinessIdempotencyStore<PricingWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveVendorBranchCommand>
{
    public async Task<Result> Handle(ArchiveVendorBranchCommand request, CancellationToken cancellationToken)
    {
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false, "branches", request.Id);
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

            VendorBranch? branch = await vendorBranchRepository.GetByIdAsync(request.Id, token);
            if (branch is null)
            {
                return Result.Failure(VendorBranchErrors.NotFound(request.Id));
            }

            vendorBranchRepository.SetOriginalRowVersion(branch, rowVersion.Value);
            branch.Archive();
            idempotency.Complete(reservation, branch.Id, dateTimeProvider.UtcNow);
            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            VendorBranchErrors.ConcurrencyConflict, VendorBranchErrors.CodeAlreadyExists, cancellationToken);


        return result;
    }
}