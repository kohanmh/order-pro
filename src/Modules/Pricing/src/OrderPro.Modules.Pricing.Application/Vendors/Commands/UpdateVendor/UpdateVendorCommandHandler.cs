using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.Receipts;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.UpdateVendor;

internal sealed class UpdateVendorCommandHandler(
    IVendorRepository vendorRepository,
    IPricingMutationReceiptRepository receiptRepository,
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
        vendor.Configure(
            request.Phone,
            request.Address,
            request.EconomicCode,
            request.ImagePath,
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

        return await unitOfWork.SaveAsync(
            VendorErrors.ConcurrencyConflict,
            VendorErrors.CodeAlreadyExists,
            cancellationToken);
    }
}
