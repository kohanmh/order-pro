using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.MapStoreVendorBranch;

internal sealed class MapStoreVendorBranchCommandHandler(
    IStoreCommandRepository storeRepository,
    ICustomerMutationReceiptCommandRepository receiptRepository,
    IPricingClient pricingClient,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<MapStoreVendorBranchCommand, Guid>
{
    public async Task<Result<Guid>> Handle(MapStoreVendorBranchCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.StoreId,
            request.VendorId,
            request.VendorBranchId,
            request.ActualBranchVendorId);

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

        if (!await storeRepository.ExistsAsync(entity => entity.Id == request.StoreId, cancellationToken))
        {
            return Result.Failure<Guid>(StoreErrors.NotFound(request.StoreId));
        }

        VendorBranchLookup? actualBranch = (await pricingClient.GetVendorBranchesAsync(
            [request.VendorBranchId], cancellationToken)).SingleOrDefault();
        if (actualBranch is null || actualBranch.VendorId != request.VendorId)
        {
            return Result.Failure<Guid>(StoreErrors.VendorBranchMismatch);
        }

        IReadOnlyList<StoreVendorBranch> mapped =
            await storeRepository.ListVendorBranchesAsync(request.StoreId, cancellationToken);
        if (mapped.Any(item =>
                item.VendorId == request.VendorId && item.VendorBranchId == request.VendorBranchId))
        {
            return Result.Failure<Guid>(StoreErrors.VendorBranchDuplicate);
        }

        if (mapped.Any(item => item.VendorId == request.VendorId))
        {
            return Result.Failure<Guid>(StoreErrors.VendorAlreadyHasBranch);
        }

        Result<StoreVendorBranch> createResult = StoreVendorBranch.Create(
            request.StoreId,
            request.VendorId,
            request.VendorBranchId,
            actualBranch.VendorId);

        if (createResult.IsFailure)
        {
            return Result.Failure<Guid>(createResult.Error);
        }

        storeRepository.InsertVendorBranch(createResult.Value);
        receiptRepository.Insert(CustomerMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            createResult.Value.Id,
            dateTimeProvider.UtcNow));

        Result saveResult = await unitOfWork.SaveWithConcurrencyAsync(
            StoreErrors.ConcurrencyConflict,
            CustomerWriteErrors.StoreVendorBranch,
            StoreErrors.VendorAlreadyHasBranch,
            cancellationToken);

        return saveResult.IsFailure ? Result.Failure<Guid>(saveResult.Error) : createResult.Value.Id;
    }
}
