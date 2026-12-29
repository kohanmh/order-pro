using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.DeactivateMyStore;

internal sealed class DeactivateMyStoreCommandHandler(
    ICustomerCommandRepository customers,
    IStoreCommandRepository stores,
    ICustomerAccessCommandRepository access,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions,
    IDateTimeProvider clock)
    : ICommandHandler<DeactivateMyStoreCommand>
{
    public Task<Result> Handle(DeactivateMyStoreCommand request, CancellationToken cancellationToken) =>
        CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(unitOfWork, token => DeactivateAsync(request, token), TransactionIsolation.Serializable, ct),
            StoreErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);

    private async Task<Result> DeactivateAsync(DeactivateMyStoreCommand request, CancellationToken cancellationToken)
    {
        if (!await customers.TryLockRegistrationAsync(cancellationToken))
        {
            return Result.Failure(StoreErrors.ConcurrencyConflict);
        }

        Store? store = await stores.GetByIdAsync(request.StoreId, cancellationToken);
        if (store is null || store.CustomerId != request.CustomerId
            || !await access.IsMemberAsync(request.UserId, request.CustomerId, cancellationToken))
        {
            return Result.Failure(StoreErrors.NotFound(request.StoreId));
        }

        IReadOnlyList<Guid> grants = await access.GetStoreGrantIdsAsync(request.UserId, request.CustomerId, cancellationToken);
        if (grants.Count > 0 && !grants.Contains(store.Id))
        {
            return Result.Failure(StoreErrors.NotFound(request.StoreId));
        }

        return store.SetActive(false, clock.UtcNow);
    }
}
