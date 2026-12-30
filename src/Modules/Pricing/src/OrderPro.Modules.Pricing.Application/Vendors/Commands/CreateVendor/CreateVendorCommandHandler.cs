using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.CreateVendor;

internal sealed class CreateVendorCommandHandler(
    IVendorCommandRepository vendorRepository,
    IBusinessIdempotencyStore<PricingWriteModule> idempotency,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVendorCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateVendorCommand request, CancellationToken cancellationToken)
    {
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            request.Name,
            request.Code,
            request.Phone,
            request.Address,
            request.EconomicCode,
            request.ImagePath,
            request.IsActive);

        Result<BusinessIdempotencyRequest> operation = PricingIdempotency.CreateRequest(request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure<Guid>(operation.Error);
        }

        string? tempSource = null;

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation is { Status: BusinessIdempotencyStatus.Replay, ResourceId: Guid resourceId }
                    ? Result.Success(resourceId) : Result.Failure<Guid>(PricingErrors.IdempotencyConflict);
            }

            Result<VendorImagePlan> imagePlan = await VendorImagePlanner.PlanAsync(
                storage,
                request.ImagePath,
                token);
            if (imagePlan.IsFailure)
            {
                return Result.Failure<Guid>(imagePlan.Error);
            }

            var vendor = Vendor.Create(request.Name, request.Code, dateTimeProvider.UtcNow);
            vendor.Configure(
                request.Phone,
                request.Address,
                request.EconomicCode,
                imagePlan.Value.LogicalPath,
                request.IsActive);

            if (await vendorRepository.IsCodeTakenAsync(vendor.Code, null, token))
            {
                return Result.Failure<Guid>(VendorErrors.CodeAlreadyExists);
            }

            vendorRepository.Add(vendor);
            tempSource = imagePlan.Value.TempSource;
            idempotency.Complete(reservation, vendor.Id, dateTimeProvider.UtcNow);
            return Result.Success(vendor.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            VendorErrors.ConcurrencyConflict, VendorErrors.CodeAlreadyExists, cancellationToken);

        if (result.IsSuccess && tempSource is not null)
        {
            await storage.MoveAsync(tempSource, StorageFolderKeys.Vendor, cancellationToken);
        }
        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}