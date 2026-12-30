using OrderPro.Modules.Pricing.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Commands.UpdateVendorBranch;

internal sealed class UpdateVendorBranchCommandHandler(
    IVendorCommandRepository vendorRepository,
    IVendorBranchCommandRepository vendorBranchRepository,
    IBusinessIdempotencyStore<PricingWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVendorBranchCommand>
{
    public async Task<Result> Handle(UpdateVendorBranchCommand request, CancellationToken cancellationToken)
    {
        Guid[] payments = IdentifierNormalizer.Normalize(request.SupportedPaymentMethodIds);
        Guid[] deliveries = IdentifierNormalizer.Normalize(request.SupportedDeliveryMethodIds);
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            request.Id,
            request.VendorId,
            request.Name,
            request.Code,
            request.Phone,
            request.Address,
            request.IsActive,
            string.Join(',', payments),
            string.Join(',', deliveries),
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

            if (!await vendorRepository.ExistsAsync(request.VendorId, token))
            {
                return Result.Failure(VendorErrors.NotFound(request.VendorId));
            }

            VendorBranch? branch = await vendorBranchRepository.GetForUpdateAsync(request.Id, token);
            if (branch is null)
            {
                return Result.Failure(VendorBranchErrors.NotFound(request.Id));
            }

            Result reassign = branch.ReassignVendor(request.VendorId);
            if (reassign.IsFailure)
            {
                return Result.Failure(reassign.Error);
            }

            branch.Rename(request.Name, request.Code);
            branch.Configure(request.Phone, request.Address, request.IsActive);
            await vendorBranchRepository.ReplaceMethodRestrictionsAsync(
                branch.Id,
                payments,
                deliveries,
                token);
            vendorBranchRepository.SetOriginalRowVersion(branch, rowVersion.Value);

            if (await vendorBranchRepository.IsCodeTakenAsync(branch.VendorId, branch.Code, branch.Id, token))
            {
                return Result.Failure(VendorBranchErrors.CodeAlreadyExists);
            }
            idempotency.Complete(reservation, branch.Id, dateTimeProvider.UtcNow);
            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            VendorBranchErrors.ConcurrencyConflict, VendorBranchErrors.CodeAlreadyExists, cancellationToken);


        return result;
    }
}