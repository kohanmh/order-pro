using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.MapStoreVendorBranch;

internal sealed class MapStoreVendorBranchCommandHandler(
    IStoreCommandRepository storeRepository,
    IBusinessIdempotencyStore<CustomersWriteModule> idempotency,
    IPricingClient pricingClient,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<MapStoreVendorBranchCommand, Guid>
{
    public async Task<Result<Guid>> Handle(MapStoreVendorBranchCommand request, CancellationToken cancellationToken)
    {
        if (!CustomersIdempotency.IsValidKey(request.IdempotencyKey))
        {
            return Result.Failure<Guid>(CustomerErrors.IdempotencyKeyRequired);
        }

        BusinessIdempotencyRequest operation = CustomersIdempotency.Mutation(
            "customers.map-store-vendor-branch", request.IdempotencyKey,
            [
                request.StoreId,
                request.VendorId,
                request.VendorBranchId,
                request.ActualBranchVendorId
            ]);

        BusinessIdempotencyResult existing = await idempotency.InspectAsync(operation, cancellationToken);
        if (existing.Status != BusinessIdempotencyStatus.Available)
        {
            return CustomersIdempotency.Replay(existing);
        }

        if (!await storeRepository.ExistsAsync(entity => entity.Id == request.StoreId, cancellationToken))
        {
            return Result.Failure<Guid>(StoreErrors.NotFound(request.StoreId));
        }

        VendorBranchLookup? actualBranch = (await pricingClient.GetVendorBranchesAsync(
            [request.VendorBranchId], cancellationToken)).SingleOrDefault();
        if (actualBranch is null || actualBranch.VendorId != request.VendorId)
        {
            BusinessIdempotencyResult committed = await idempotency.InspectAsync(operation, cancellationToken);
            return committed.Status is BusinessIdempotencyStatus.Replay or BusinessIdempotencyStatus.Conflict
                ? CustomersIdempotency.Replay(committed)
                : Result.Failure<Guid>(StoreErrors.VendorBranchMismatch);
        }

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return CustomersIdempotency.Replay(reservation);
            }

            IReadOnlyList<StoreVendorBranch> mapped =
                await storeRepository.ListVendorBranchesAsync(request.StoreId, token);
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

            idempotency.Complete(reservation, createResult.Value.Id, dateTimeProvider.UtcNow);
            return Result.Success(createResult.Value.Id);
        }

        Result result = await CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(unitOfWork, StageAsync, TransactionIsolation.ReadCommitted,
                retryOnDeadlock: true, cancellationToken: ct),
            StoreErrors.ConcurrencyConflict,
            CustomerWriteErrors.StoreVendorBranch,
            StoreErrors.VendorAlreadyHasBranch,
            cancellationToken: cancellationToken);
        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}
