using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.MapStoreVendorBranch;

internal sealed class MapStoreVendorBranchCommandHandler(
    IStoreCommandRepository storeRepository,
    IBusinessIdempotency<CustomersWriteModule> idempotency,
    IPricingClient pricingClient,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<MapStoreVendorBranchCommand, Guid>
{
    public async Task<Result<Guid>> Handle(MapStoreVendorBranchCommand request, CancellationToken cancellationToken)
    {
        Result keyValidation = idempotency.ValidateKey(request.IdempotencyKey);
        if (keyValidation.IsFailure)
        {
            return Result.Failure<Guid>(keyValidation.Error);
        }

        IdempotencyExecution<CustomersWriteModule, Result<Guid>> operation = CustomersOperations.MapStoreVendorBranch(request);

        async Task<IdempotencyPreparation<VendorBranchLookup>> PrepareAsync(IdempotencyPreparationContext _, CancellationToken ct)
        {
            if (!await storeRepository.ExistsAsync(entity => entity.Id == request.StoreId, ct))
            {
                return IdempotencyPreparation<VendorBranchLookup>.Reject(StoreErrors.NotFound(request.StoreId));
            }

            VendorBranchLookup? actualBranch = (await pricingClient.GetVendorBranchesAsync(
                [request.VendorBranchId], ct)).SingleOrDefault();
            if (actualBranch is null || actualBranch.VendorId != request.VendorId)
            {
                return CustomersPreflight.VendorBranchFailure<VendorBranchLookup>(StoreErrors.VendorBranchMismatch);
            }
            return IdempotencyPreparation<VendorBranchLookup>.Ready(actualBranch);
        }

        async Task<Result<Guid>> ExecuteTransactionAsync(VendorBranchLookup actualBranch,
            IdempotencyReservedMutation<CustomersWriteModule, Result<Guid>> reserve, CancellationToken flowToken)
        {
            async Task<Result> StageAsync(CancellationToken stageToken) =>
                await reserve(async (scope, token) =>
                {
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
                    return Result.Success(createResult.Value.Id);
                }, stageToken);

            Result result = await CustomerWriteErrors.MapAsync(
                ct => transactions.ExecuteAsync(unitOfWork, StageAsync, TransactionIsolation.ReadCommitted,
                    retryOnDeadlock: true, cancellationToken: ct),
                StoreErrors.ConcurrencyConflict,
                CustomerWriteErrors.StoreVendorBranch,
                StoreErrors.VendorAlreadyHasBranch,
                cancellationToken: flowToken);
            return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
        }

        return await idempotency.ExecuteAsync(operation, IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>.Primary,
            PrepareAsync, ExecuteTransactionAsync, cancellationToken);
    }
}
