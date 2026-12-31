using OrderPro.Modules.Pricing.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Commands.UpdateVendorBranch;

internal sealed class UpdateVendorBranchCommandHandler(
    IVendorCommandRepository vendorRepository,
    IVendorBranchCommandRepository vendorBranchRepository,
    IBusinessIdempotency<PricingWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVendorBranchCommand>
{
    public async Task<Result> Handle(UpdateVendorBranchCommand request, CancellationToken cancellationToken)
    {
        Guid[] payments = IdentifierNormalizer.Normalize(request.SupportedPaymentMethodIds);
        Guid[] deliveries = IdentifierNormalizer.Normalize(request.SupportedDeliveryMethodIds);
        Result<IdempotencyExecution<PricingWriteModule, Result>> operation = PricingOperations.UpdateVendorBranch(request, payments, deliveries);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        async Task<Result> StageAsync(IIdempotencyReservationScope<PricingWriteModule> receipt, CancellationToken token)
        {
            Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, PricingErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure(rowVersion.Error);
            }

            if (!await vendorRepository.ExistsAsync(request.VendorId, token))
            {
                return Result.Failure(VendorErrors.NotFound(request.VendorId));
            }

            VendorBranch? branch = await vendorBranchRepository.GetForUpdateAsync(request.Id, token);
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
                token);
            vendorBranchRepository.SetOriginalRowVersion(branch, rowVersion.Value);

            if (await vendorBranchRepository.IsCodeTakenAsync(branch.VendorId, branch.Code, branch.Id, token))
            {
                return Result.Failure(VendorBranchErrors.CodeAlreadyExists);
            }
            receipt.SetResourceReference(branch.Id);
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);
            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            token => idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            VendorBranchErrors.ConcurrencyConflict, VendorBranchErrors.CodeAlreadyExists, cancellationToken);

        return result;
    }
}