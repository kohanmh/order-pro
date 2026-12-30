using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Commands.CreateVendorBranch;

internal sealed class CreateVendorBranchCommandHandler(
    IVendorCommandRepository vendorRepository,
    IVendorBranchCommandRepository vendorBranchRepository,
    IBusinessIdempotencyStore<PricingWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVendorBranchCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateVendorBranchCommand request, CancellationToken cancellationToken)
    {
        Guid[] payments = IdentifierNormalizer.Normalize(request.SupportedPaymentMethodIds);
        Guid[] deliveries = IdentifierNormalizer.Normalize(request.SupportedDeliveryMethodIds);
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            request.VendorId,
            request.Name,
            request.Code,
            request.Phone,
            request.Address,
            request.IsActive,
            string.Join(',', payments),
            string.Join(',', deliveries));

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

            if (!await vendorRepository.ExistsAsync(request.VendorId, token))
            {
                return Result.Failure<Guid>(VendorErrors.NotFound(request.VendorId));
            }

            Result<VendorBranch> createResult = VendorBranch.Create(request.VendorId, request.Name, request.Code);
            if (createResult.IsFailure)
            {
                return Result.Failure<Guid>(createResult.Error);
            }

            VendorBranch branch = createResult.Value;
            branch.Configure(request.Phone, request.Address, request.IsActive);
            branch.ReplaceMethodRestrictions(payments, deliveries);

            if (await vendorBranchRepository.IsCodeTakenAsync(branch.VendorId, branch.Code, null, token))
            {
                return Result.Failure<Guid>(VendorBranchErrors.CodeAlreadyExists);
            }

            vendorBranchRepository.Add(branch);
            idempotency.Complete(reservation, branch.Id, dateTimeProvider.UtcNow);
            return Result.Success(branch.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            VendorBranchErrors.ConcurrencyConflict, VendorBranchErrors.CodeAlreadyExists, cancellationToken);


        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}