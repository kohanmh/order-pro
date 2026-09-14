using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerMembership;

internal sealed class GrantCustomerMembershipCommandHandler(
    ICustomerRepository customerRepository,
    ICustomerAccessRepository accessRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<GrantCustomerMembershipCommand>
{
    public async Task<Result> Handle(GrantCustomerMembershipCommand request, CancellationToken cancellationToken)
    {
        if (!await customerRepository.ExistsAsync(request.CustomerId, cancellationToken))
        {
            return Result.Failure(CustomerErrors.NotFound(request.CustomerId));
        }

        await accessRepository.GrantMembershipAsync(request.UserId, request.CustomerId, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
