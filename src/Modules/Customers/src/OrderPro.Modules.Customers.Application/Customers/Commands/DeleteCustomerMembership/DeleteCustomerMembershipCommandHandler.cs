using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomerMembership;

internal sealed class DeleteCustomerMembershipCommandHandler(
    ICustomerAccessCommandRepository accessRepository,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<DeleteCustomerMembershipCommand>
{
    public async Task<Result> Handle(DeleteCustomerMembershipCommand request, CancellationToken cancellationToken)
    {
        bool removed = await accessRepository.RevokeMembershipAsync(request.Id, cancellationToken);
        if (!removed)
        {
            return Result.Failure(CustomerErrors.MembershipNotFound(request.Id));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
