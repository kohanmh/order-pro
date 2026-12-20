using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCategories;

internal sealed class GetCustomerCategoriesQueryHandler(ICustomerQueryRepository repository)
    : IQueryHandler<GetCustomerCategoriesQuery, IReadOnlyList<CustomerCategoryResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerCategoryResponse>>> Handle(
        GetCustomerCategoriesQuery request,
        CancellationToken cancellationToken)
    {

        int exists = await repository.CustomerExistsAsync(request.CustomerId, cancellationToken);
        if (exists == 0)
        {
            return Result.Failure<IReadOnlyList<CustomerCategoryResponse>>(CustomerErrors.NotFound(request.CustomerId));
        }

        IReadOnlyList<CustomerCategoryResponse> items = await repository.GetAssignedCustomerCategoriesAsync(request.CustomerId, cancellationToken);

        return Result.Success(items);
    }
}
