using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetAll;

internal sealed class GetAllCustomerCategoriesQueryHandler(ICategoryQueryRepository repository)
    : IQueryHandler<GetAllCustomerCategoriesQuery, IReadOnlyList<CustomerCategoryLookupResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerCategoryLookupResponse>>> Handle(
        GetAllCustomerCategoriesQuery request,
        CancellationToken cancellationToken)
    {

        IReadOnlyList<CustomerCategoryLookupResponse> items = await repository.GetAllCustomerCategoriesAsync(request.OnlyActive, cancellationToken);

        return Result.Success(items);
    }
}
