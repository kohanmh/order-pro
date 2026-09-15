using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.Receipts;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.ArchiveVendor;

internal sealed class ArchiveVendorCommandHandler(
    IVendorRepository vendorRepository,
    IPricingMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveVendorCommand>
{
    public async Task<Result> Handle(ArchiveVendorCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("vendors", request.Id);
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
        vendor.Archive();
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
