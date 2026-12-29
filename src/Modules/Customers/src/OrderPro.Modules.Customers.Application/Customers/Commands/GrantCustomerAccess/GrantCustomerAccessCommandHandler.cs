using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerAccess;

internal sealed class GrantCustomerAccessCommandHandler(
    ICustomerCommandRepository customerRepository,
    IStoreCommandRepository storeRepository,
    ICustomerAccessCommandRepository accessRepository,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<GrantCustomerAccessCommand>
{
    public Task<Result> Handle(GrantCustomerAccessCommand request, CancellationToken cancellationToken) =>
        transactions.ExecuteAsync(unitOfWork, ct => GrantAsync(request, ct),
            TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: cancellationToken);

    private async Task<Result> GrantAsync(GrantCustomerAccessCommand request, CancellationToken cancellationToken)
    {
        GrantCustomerAccessAssignment[] assignments = [.. request.Assignments.OrderBy(item => item.CustomerId)];
        if (!await customerRepository.TryLockRegistrationAsync(cancellationToken))
        {
            return Result.Failure(CustomerErrors.ConcurrencyConflict);
        }

        foreach (GrantCustomerAccessAssignment assignment in assignments)
        {
            if (!await customerRepository.ExistsUndeletedAsync(assignment.CustomerId, cancellationToken))
            {
                return Result.Failure(CustomerErrors.NotFound(assignment.CustomerId));
            }

            await accessRepository.GrantMembershipAsync(request.UserId, assignment.CustomerId, cancellationToken);

            foreach (Guid storeId in assignment.StoreIds.Where(id => id != Guid.Empty).Distinct())
            {
                if (!await storeRepository.ExistsForCustomerAsync(storeId, assignment.CustomerId, cancellationToken))
                {
                    return Result.Failure(StoreErrors.NotFound(storeId));
                }

                await accessRepository.GrantStoreAccessAsync(
                    request.UserId,
                    assignment.CustomerId,
                    storeId,
                    cancellationToken);
            }
        }

        return Result.Success();
    }
}
