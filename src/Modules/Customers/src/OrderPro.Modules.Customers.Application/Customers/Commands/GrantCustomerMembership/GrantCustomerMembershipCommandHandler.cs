using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerMembership;

internal sealed class GrantCustomerMembershipCommandHandler(
    ICustomerRepository customerRepository,
    ICustomerAccessRepository accessRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<GrantCustomerMembershipCommand>
{
    public Task<Result> Handle(GrantCustomerMembershipCommand request, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteRegistrationAsync(async ct =>
        {
            if (!await customerRepository.ExistsAsync(request.CustomerId, ct))
            {
                return Result.Failure(CustomerErrors.NotFound(request.CustomerId));
            }

            await customerRepository.LockAsync(request.CustomerId, ct);
            unitOfWork.ClearChanges();
            if (!await customerRepository.ExistsAsync(request.CustomerId, ct))
            {
                return Result.Failure(CustomerErrors.NotFound(request.CustomerId));
            }

            await accessRepository.GrantMembershipAsync(request.UserId, request.CustomerId, ct);
            return Result.Success();
        }, CustomerErrors.ConcurrencyConflict, cancellationToken);
}
