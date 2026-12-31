using OrderPro.Modules.Pricing.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.UpdateVendor;

internal sealed class UpdateVendorCommandHandler(
    IVendorCommandRepository vendorRepository,
    IBusinessIdempotency<PricingWriteModule> idempotency,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVendorCommand>
{
    public async Task<Result> Handle(UpdateVendorCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<PricingWriteModule, Result>> operation = PricingOperations.UpdateVendor(request);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        string? tempSource = null;
        string? previousPath = null;
        string? storedPath = null;

        async Task<Result> StageAsync(IIdempotencyReservationScope<PricingWriteModule> receipt, CancellationToken token)
        {
            Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, PricingErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure(rowVersion.Error);
            }

            Vendor? vendor = await vendorRepository.GetByIdAsync(request.Id, token);
            if (vendor is null)
            {
                return Result.Failure(VendorErrors.NotFound(request.Id));
            }

            vendorRepository.SetOriginalRowVersion(vendor, rowVersion.Value);
            vendor.Rename(request.Name, request.Code);

            previousPath = VendorImagePlanner.Normalize(storage, vendor.ImagePath);
            string? logicalPath = previousPath.Length == 0 ? null : previousPath;
            if (!VendorImagePlanner.SamePath(storage, request.ImagePath, vendor.ImagePath))
            {
                Result<VendorImagePlan> imagePlan = await VendorImagePlanner.PlanAsync(storage, request.ImagePath, token);
                if (imagePlan.IsFailure)
                {
                    return Result.Failure(imagePlan.Error);
                }

                logicalPath = imagePlan.Value.LogicalPath;
                tempSource = imagePlan.Value.TempSource;
            }

            vendor.Configure(request.Phone, request.Address, request.EconomicCode, logicalPath, request.IsActive);

            if (await vendorRepository.IsCodeTakenAsync(vendor.Code, vendor.Id, token))
            {
                return Result.Failure(VendorErrors.CodeAlreadyExists);
            }
            storedPath = VendorImagePlanner.Normalize(storage, vendor.ImagePath);
            receipt.SetResourceReference(vendor.Id);
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);
            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            token => idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            VendorErrors.ConcurrencyConflict, VendorErrors.CodeAlreadyExists, cancellationToken);

        if (result.IsSuccess)
        {
            if (tempSource is not null)
            {
                await storage.MoveAsync(tempSource, StorageFolderKeys.Vendor, cancellationToken);
            }

            if (previousPath is { Length: > 0 } && storedPath is not null
                && !VendorImagePlanner.SamePath(storage, previousPath, storedPath))
            {
                await storage.DeleteAsync(previousPath, cancellationToken);
            }
        }
        return result;
    }
}