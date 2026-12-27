using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerAccess;

internal sealed class GrantCustomerAccessCommandHandler(
    ICustomerRepository customerRepository,
    IStoreRepository storeRepository,
    ICustomerAccessRepository accessRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<GrantCustomerAccessCommand>
{
    public Task<Result> Handle(GrantCustomerAccessCommand request, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteRegistrationAsync(
            ct => GrantAsync(request, ct), CustomerErrors.ConcurrencyConflict, cancellationToken);

    private async Task<Result> GrantAsync(GrantCustomerAccessCommand request, CancellationToken cancellationToken)
    {
        GrantCustomerAccessAssignment[] assignments = [.. request.Assignments.OrderBy(item => item.CustomerId)];
        foreach (GrantCustomerAccessAssignment assignment in assignments)
        {
            if (!await customerRepository.ExistsAsync(assignment.CustomerId, cancellationToken))
            {
                return Result.Failure(CustomerErrors.NotFound(assignment.CustomerId));
            }

            await customerRepository.LockAsync(assignment.CustomerId, cancellationToken);
        }

        unitOfWork.ClearChanges();
        foreach (GrantCustomerAccessAssignment assignment in assignments)
        {
            if (!await customerRepository.ExistsAsync(assignment.CustomerId, cancellationToken))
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
