using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Identifiers;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.AssignCustomerCategory;

internal sealed class AssignCustomerCategoryCommandHandler(
    ICustomerCommandRepository customerRepository,
    ICustomerCategoryCommandRepository customerCategoryRepository,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<AssignCustomerCategoryCommand>
{
    public async Task<Result> Handle(AssignCustomerCategoryCommand request, CancellationToken cancellationToken)
    {
        Guid[] categoryIds = IdentifierNormalizer.Normalize(request.CategoryIds);
        if (categoryIds.Length == 0)
        {
            return Result.Failure(CustomerErrors.InvalidCategories);
        }

        if (!await customerRepository.ExistsUndeletedAsync(request.CustomerId, cancellationToken))
        {
            return Result.Failure(CustomerErrors.NotFound(request.CustomerId));
        }

        if (!await customerCategoryRepository.AreAllActiveAsync(categoryIds, cancellationToken))
        {
            return Result.Failure(CustomerErrors.InvalidCategories);
        }

        var assigned = (await customerRepository.GetAssignedCategoryIdsAsync(request.CustomerId, cancellationToken))
            .ToHashSet();

        foreach (Guid categoryId in categoryIds)
        {
            if (assigned.Add(categoryId))
            {
                customerRepository.AddCategoryMembership(
                    CustomerCategoryMembership.Create(request.CustomerId, categoryId));
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
