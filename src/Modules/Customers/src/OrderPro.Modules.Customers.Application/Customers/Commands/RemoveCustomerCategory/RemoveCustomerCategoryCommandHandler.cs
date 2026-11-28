using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.RemoveCustomerCategory;

internal sealed class RemoveCustomerCategoryCommandHandler(
    ICustomerRepository customerRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<RemoveCustomerCategoryCommand>
{
    public async Task<Result> Handle(RemoveCustomerCategoryCommand request, CancellationToken cancellationToken)
    {
        if (!await customerRepository.ExistsAsync(request.CustomerId, cancellationToken))
        {
            return Result.Failure(CustomerErrors.NotFound(request.CustomerId));
        }

        CustomerCategoryMembership? membership = await customerRepository.GetCategoryMembershipAsync(request.CustomerId, request.CategoryId, cancellationToken);

        if (membership is null)
        {
            return Result.Failure(CustomerErrors.CategoryNotAssigned);
        }

        customerRepository.RemoveCategoryMembership(membership);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
