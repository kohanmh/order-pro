using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.Receipts;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.UpdateVendorBranch;

internal sealed class UpdateVendorBranchCommandHandler(
    IVendorRepository vendorRepository,
    IVendorBranchRepository vendorBranchRepository,
    IPricingMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVendorBranchCommand>
{
    public async Task<Result> Handle(UpdateVendorBranchCommand request, CancellationToken cancellationToken)
    {
        Guid[] payments = IdentifierNormalizer.Normalize(request.SupportedPaymentMethodIds);
        Guid[] deliveries = IdentifierNormalizer.Normalize(request.SupportedDeliveryMethodIds);
        string fingerprint = IdempotencyFingerprint.Compute(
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

        if (!await vendorRepository.ExistsAsync(request.VendorId, cancellationToken))
        {
            return Result.Failure(VendorErrors.NotFound(request.VendorId));
        }

        VendorBranch? branch = await vendorBranchRepository.GetForUpdateAsync(request.Id, cancellationToken);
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
            cancellationToken);
        vendorBranchRepository.SetOriginalRowVersion(branch, rowVersion.Value);

        if (await vendorBranchRepository.IsCodeTakenAsync(branch.VendorId, branch.Code, branch.Id, cancellationToken))
        {
            return Result.Failure(VendorBranchErrors.CodeAlreadyExists);
        }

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
