using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.PricingMutationReceipts;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.UpdateVendor;

internal sealed class UpdateVendorCommandHandler(
    IVendorRepository vendorRepository,
    IPricingMutationReceiptRepository receiptRepository,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVendorCommand>
{
    public async Task<Result> Handle(UpdateVendorCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
            request.Name,
            request.Code,
            request.Phone,
            request.Address,
            request.EconomicCode,
            request.ImagePath,
            request.IsActive,
            request.RowVersion);

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return Result.Success();
        }

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, PricingErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure(rowVersion.Error);
        }

        Vendor? vendor = await vendorRepository.GetAsync(request.Id, cancellationToken);
        if (vendor is null)
        {
            return Result.Failure(VendorErrors.NotFound(request.Id));
        }

        vendorRepository.SetOriginalRowVersion(vendor, rowVersion.Value);
        vendor.Rename(request.Name, request.Code);

        string previousPath = VendorImagePlanner.Normalize(storage, vendor.ImagePath);
        string? logicalPath = previousPath.Length == 0 ? null : previousPath;
        string? tempSource = null;
        if (!VendorImagePlanner.SamePath(storage, request.ImagePath, vendor.ImagePath))
        {
            Result<VendorImagePlan> imagePlan = await VendorImagePlanner.PlanAsync(
                storage,
                request.ImagePath,
                cancellationToken);
            if (imagePlan.IsFailure)
            {
                return Result.Failure(imagePlan.Error);
            }

            logicalPath = imagePlan.Value.LogicalPath;
            tempSource = imagePlan.Value.TempSource;
        }

        vendor.Configure(
            request.Phone,
            request.Address,
            request.EconomicCode,
            logicalPath,
            request.IsActive);

        if (await vendorRepository.IsCodeTakenAsync(vendor.Code, vendor.Id, cancellationToken))
        {
            return Result.Failure(VendorErrors.CodeAlreadyExists);
        }

        receiptRepository.Insert(PricingMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            vendor.Id,
            dateTimeProvider.UtcNow));

        Result saveResult = await unitOfWork.SaveAsync(
            VendorErrors.ConcurrencyConflict,
            VendorErrors.CodeAlreadyExists,
            cancellationToken);

        if (saveResult.IsFailure)
        {
            return saveResult;
        }

        if (tempSource is not null)
        {
            await storage.MoveAsync(tempSource, StorageFolderKeys.Vendor, cancellationToken);
        }

        string storedPath = VendorImagePlanner.Normalize(storage, vendor.ImagePath);
        if (previousPath.Length > 0 && !VendorImagePlanner.SamePath(storage, previousPath, storedPath))
        {
            await storage.DeleteAsync(previousPath, cancellationToken);
        }

        return Result.Success();
    }
}
