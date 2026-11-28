using OrderPro.Modules.Pricing.Domain.PricingMutationReceipts;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.CreateVendor;

internal sealed class CreateVendorCommandHandler(
    IVendorRepository vendorRepository,
    IPricingMutationReceiptRepository receiptRepository,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVendorCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateVendorCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.Name,
            request.Code,
            request.Phone,
            request.Address,
            request.EconomicCode,
            request.ImagePath,
            request.IsActive);

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure<Guid>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return replay.ResourceId;
        }

        Result<VendorImagePlan> imagePlan = await VendorImagePlanner.PlanAsync(
            storage,
            request.ImagePath,
            cancellationToken);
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

        if (await vendorRepository.IsCodeTakenAsync(vendor.Code, null, cancellationToken))
        {
            return Result.Failure<Guid>(VendorErrors.CodeAlreadyExists);
        }

        vendorRepository.Insert(vendor);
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
            return Result.Failure<Guid>(saveResult.Error);
        }

        if (imagePlan.Value.TempSource is not null)
        {
            await storage.MoveAsync(imagePlan.Value.TempSource, StorageFolderKeys.Vendor, cancellationToken);
        }

        return vendor.Id;
    }
}
