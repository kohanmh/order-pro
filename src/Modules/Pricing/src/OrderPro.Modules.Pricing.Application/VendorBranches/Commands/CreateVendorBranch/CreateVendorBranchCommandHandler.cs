using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Commands.CreateVendorBranch;

internal sealed class CreateVendorBranchCommandHandler(
    IVendorCommandRepository vendorRepository,
    IVendorBranchCommandRepository vendorBranchRepository,
    IBusinessIdempotency<PricingWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVendorBranchCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateVendorBranchCommand request, CancellationToken cancellationToken)
    {
        Guid[] payments = IdentifierNormalizer.Normalize(request.SupportedPaymentMethodIds);
        Guid[] deliveries = IdentifierNormalizer.Normalize(request.SupportedDeliveryMethodIds);
        Result<IdempotencyExecution<PricingWriteModule, Result<Guid>>> operation = PricingOperations.CreateVendorBranch(request, payments, deliveries);
        if (operation.IsFailure)
        {
            return Result.Failure<Guid>(operation.Error);
        }

        async Task<Result<Guid>> StageAsync(IIdempotencyReservationScope<PricingWriteModule> receipt, CancellationToken token)
        {
            if (!await vendorRepository.ExistsAsync(request.VendorId, token))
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

            if (await vendorBranchRepository.IsCodeTakenAsync(branch.VendorId, branch.Code, null, token))
            {
                return Result.Failure<Guid>(VendorBranchErrors.CodeAlreadyExists);
            }

            vendorBranchRepository.Add(branch);
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);
            return Result.Success(branch.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            async token => await idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            VendorBranchErrors.ConcurrencyConflict, VendorBranchErrors.CodeAlreadyExists, cancellationToken);

        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}