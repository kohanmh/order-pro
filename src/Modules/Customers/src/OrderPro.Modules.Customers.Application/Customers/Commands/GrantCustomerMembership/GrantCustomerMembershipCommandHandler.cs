using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerMembership;

internal sealed class GrantCustomerMembershipCommandHandler(
    ICustomerCommandRepository customerRepository,
    ICustomerAccessCommandRepository accessRepository,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<GrantCustomerMembershipCommand>
{
    public Task<Result> Handle(GrantCustomerMembershipCommand request, CancellationToken cancellationToken) =>
        transactions.ExecuteAsync(unitOfWork, async ct =>
        {
            if (!await customerRepository.TryLockRegistrationAsync(ct))
            {
                return Result.Failure(CustomerErrors.ConcurrencyConflict);
            }

            if (!await customerRepository.ExistsUndeletedAsync(request.CustomerId, ct))
            {
                return Result.Failure(CustomerErrors.NotFound(request.CustomerId));
            }

            await accessRepository.GrantMembershipAsync(request.UserId, request.CustomerId, ct);
            return Result.Success();
        }, TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: cancellationToken);
}
