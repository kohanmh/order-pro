using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.RemoveCustomerCategory;

internal sealed class RemoveCustomerCategoryCommandHandler(
    ICustomerCommandRepository customerRepository,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<RemoveCustomerCategoryCommand>
{
    public Task<Result> Handle(RemoveCustomerCategoryCommand request, CancellationToken cancellationToken) =>
        transactions.ExecuteAsync(unitOfWork, ct => StageAsync(request, ct),
            TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: cancellationToken);

    private async Task<Result> StageAsync(RemoveCustomerCategoryCommand request, CancellationToken cancellationToken)
    {
        if (!await customerRepository.ExistsUndeletedAsync(request.CustomerId, cancellationToken))
        {
            return Result.Failure(CustomerErrors.NotFound(request.CustomerId));
        }

        CustomerCategoryMembership? membership = await customerRepository.GetCategoryMembershipAsync(request.CustomerId, request.CategoryId, cancellationToken);

        if (membership is null)
        {
            return Result.Failure(CustomerErrors.CategoryNotAssigned);
        }

        customerRepository.RemoveCategoryMembership(membership);

        return Result.Success();
    }
}
