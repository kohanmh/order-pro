using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Domain.Receipts;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.CreateVendorBranch;

internal sealed class CreateVendorBranchCommandHandler(
    IVendorRepository vendorRepository,
    IVendorBranchRepository vendorBranchRepository,
    IPricingMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVendorBranchCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateVendorBranchCommand request, CancellationToken cancellationToken)
    {
        Guid[] payments = IdentifierNormalizer.Normalize(request.SupportedPaymentMethodIds);
        Guid[] deliveries = IdentifierNormalizer.Normalize(request.SupportedDeliveryMethodIds);
        string fingerprint = IdempotencyFingerprint.Compute(
            request.VendorId,
            request.Name,
            request.Code,
            request.Phone,
            request.Address,
            request.IsActive,
            string.Join(',', payments),
            string.Join(',', deliveries));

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

        if (!await vendorRepository.ExistsAsync(request.VendorId, cancellationToken))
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

        if (await vendorBranchRepository.IsCodeTakenAsync(branch.VendorId, branch.Code, null, cancellationToken))
        {
            return Result.Failure<Guid>(VendorBranchErrors.CodeAlreadyExists);
        }

        vendorBranchRepository.Insert(branch);
        receiptRepository.Insert(PricingMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            branch.Id,
            dateTimeProvider.UtcNow));

        Result saveResult = await unitOfWork.SaveAsync(
            VendorBranchErrors.ConcurrencyConflict,
            VendorBranchErrors.CodeAlreadyExists,
            cancellationToken);

        return saveResult.IsFailure ? Result.Failure<Guid>(saveResult.Error) : branch.Id;
    }
}
