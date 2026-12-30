using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.GrantStoreAccess;

internal sealed class GrantStoreAccessCommandHandler(
    IStoreCommandRepository storeRepository,
    ICustomerAccessCommandRepository accessRepository,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<GrantStoreAccessCommand>
{
    public Task<Result> Handle(GrantStoreAccessCommand request, CancellationToken cancellationToken) =>
        transactions.ExecuteAsync(unitOfWork, async ct =>
        {
            // The existence check and insert must agree under concurrent identical grants.
            // Reuse the same isolation and bounded deadlock retry as GrantCustomerAccess.
            if (!await storeRepository.ExistsForCustomerAsync(request.StoreId, request.CustomerId, ct))
            {
                return Result.Failure(StoreErrors.NotFound(request.StoreId));
            }

            await accessRepository.GrantStoreAccessAsync(request.UserId, request.CustomerId, request.StoreId, ct);
            return Result.Success();
        }, TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: cancellationToken);
}
