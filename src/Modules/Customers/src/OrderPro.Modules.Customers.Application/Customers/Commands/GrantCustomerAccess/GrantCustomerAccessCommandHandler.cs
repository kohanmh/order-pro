using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerAccess;

internal sealed class GrantCustomerAccessCommandHandler(
    ICustomerCommandRepository customerRepository,
    IStoreCommandRepository storeRepository,
    ICustomerAccessCommandRepository accessRepository,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<GrantCustomerAccessCommand>
{
    public async Task<Result> Handle(GrantCustomerAccessCommand request, CancellationToken cancellationToken)
    {
        foreach (GrantCustomerAccessAssignment assignment in request.Assignments)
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

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
