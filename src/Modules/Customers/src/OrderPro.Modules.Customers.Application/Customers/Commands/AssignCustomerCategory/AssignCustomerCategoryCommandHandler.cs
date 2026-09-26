using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.AssignCustomerCategory;

internal sealed class AssignCustomerCategoryCommandHandler(
    ICustomerRepository customerRepository,
    ICustomerCategoryRepository customerCategoryRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<AssignCustomerCategoryCommand>
{
    public async Task<Result> Handle(AssignCustomerCategoryCommand request, CancellationToken cancellationToken)
    {
        if (!await customerRepository.ExistsAsync(request.CustomerId, cancellationToken))
        {
            return Result.Failure(CustomerErrors.NotFound(request.CustomerId));
        }

        if (!await customerCategoryRepository.AreAllActiveAsync([request.CategoryId], cancellationToken))
        {
            return Result.Failure(CustomerErrors.InvalidCategories);
        }

        if (await customerRepository.HasCategoryMembershipAsync(request.CustomerId, request.CategoryId, cancellationToken))
        {
            return Result.Failure(CustomerErrors.CategoryAlreadyAssigned);
        }

        customerRepository.AddCategoryMembership(
            CustomerCategoryMembership.Create(request.CustomerId, request.CategoryId));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
