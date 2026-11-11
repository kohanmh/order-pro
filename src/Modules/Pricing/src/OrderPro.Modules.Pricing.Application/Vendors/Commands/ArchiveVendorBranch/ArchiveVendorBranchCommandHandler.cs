using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.Receipts;
using OrderPro.Modules.Pricing.Domain.VendorBranches;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.ArchiveVendorBranch;

internal sealed class ArchiveVendorBranchCommandHandler(
    IVendorBranchRepository vendorBranchRepository,
    IPricingMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveVendorBranchCommand>
{
    public async Task<Result> Handle(ArchiveVendorBranchCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("branches", request.Id);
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

        VendorBranch? branch = await vendorBranchRepository.GetAsync(request.Id, cancellationToken);
        if (branch is null)
        {
            return Result.Failure(VendorBranchErrors.NotFound(request.Id));
        }

        vendorBranchRepository.SetOriginalRowVersion(branch, rowVersion.Value);
        branch.Archive();
        receiptRepository.Insert(PricingMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            branch.Id,
            dateTimeProvider.UtcNow));

        return await unitOfWork.SaveAsync(
            VendorBranchErrors.ConcurrencyConflict,
            VendorBranchErrors.CodeAlreadyExists,
            cancellationToken);
    }
}
