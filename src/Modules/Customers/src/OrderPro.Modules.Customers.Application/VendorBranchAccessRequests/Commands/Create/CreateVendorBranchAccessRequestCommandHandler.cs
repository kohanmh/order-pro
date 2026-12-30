using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Commands.Create;

internal sealed class CreateVendorBranchAccessRequestCommandHandler(
    IVendorBranchAccessRequestCommandRepository repository,
    IStoreCommandRepository storeRepository,
    IPricingVendorDirectoryApi pricingApi,
    ICustomerCommandRepository customerRepository,
    ICustomerAccessCommandRepository accessRepository,
    ICustomerSearchScope authorization,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<CreateVendorBranchAccessRequestCommand, Guid>
{
    public async Task<Result<Guid>> Handle(
        CreateVendorBranchAccessRequestCommand command,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<VendorLookup> vendors = await pricingApi.GetVendorsAsync(cancellationToken);
        if (!vendors.Any(x => x.Id == command.VendorId))
        {
            return Result.Failure<Guid>(StoreErrors.VendorNotFound);
        }

        Result<VendorBranchAccessRequest> request = VendorBranchAccessRequest.Create(
            command.UserId,
            command.CustomerId,
            command.StoreId,
            command.VendorId,
            dateTimeProvider.UtcNow);

        if (request.IsFailure)
        {
            return Result.Failure<Guid>(request.Error);
        }

        Result<CustomerSearchScope> access = await authorization.ResolveAsync(command.UserId, cancellationToken);
        if (access.IsFailure || access.Value.DelegatedStoreId.HasValue)
        {
            return Result.Failure<Guid>(StoreOrderableAccess.Denied);
        }

        async Task<Result> StageAsync(CancellationToken ct)
        {
            if (!await customerRepository.ExistsAsync(
                    customer => customer.Id == command.CustomerId && customer.IsActive && !customer.IsDeleted, ct)
                || !await accessRepository.IsMemberAsync(command.UserId, command.CustomerId, ct))
            {
                return Result.Failure(StoreErrors.CustomerNotFound);
            }

            if (!await storeRepository.ExistsAsync(
                    store => store.Id == command.StoreId && store.CustomerId == command.CustomerId && store.IsActive, ct))
            {
                return Result.Failure(StoreErrors.NotFound(command.StoreId));
            }

            IReadOnlyList<Guid> grants = await accessRepository.GetStoreGrantIdsAsync(command.UserId, command.CustomerId, ct);
            if (!CustomerAccessPolicy.CanAccessStore(isMember: true, command.StoreId, grants.ToHashSet()))
            {
                return Result.Failure(StoreErrors.NotFound(command.StoreId));
            }

            if (await storeRepository.ExistsStoreVendorBranchAsync(command.StoreId, command.VendorId, ct))
            {
                return Result.Failure(StoreErrors.VendorBranchAlreadyExists);
            }

            return await repository.StageIfEligibleAsync(request.Value, ct);
        }

        Result saved = await CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(unitOfWork, StageAsync,
                TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: ct),
            VendorBranchAccessRequestErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);
        return saved.IsSuccess ? Result.Success(request.Value.Id) : Result.Failure<Guid>(saved.Error);
    }
}
