using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCategories;

internal sealed class GetCustomerCategoriesQueryHandler(ICustomerQueryRepository repository)
    : IQueryHandler<GetCustomerCategoriesQuery, IReadOnlyList<CustomerCategoryResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerCategoryResponse>>> Handle(
        GetCustomerCategoriesQuery request,
        CancellationToken cancellationToken)
    {

        bool exists = await repository.CustomerExistsAsync(request.CustomerId, cancellationToken);
        if (!exists)
        {
            return Result.Failure<IReadOnlyList<CustomerCategoryResponse>>(CustomerErrors.NotFound(request.CustomerId));
        }

        IReadOnlyList<CustomerCategoryResponse> items = await repository.GetAssignedCustomerCategoriesAsync(request.CustomerId, string.IsNullOrWhiteSpace(request.SearchTerm) ? null : request.SearchTerm.Trim(), cancellationToken);

        return Result.Success(items);
    }
}
