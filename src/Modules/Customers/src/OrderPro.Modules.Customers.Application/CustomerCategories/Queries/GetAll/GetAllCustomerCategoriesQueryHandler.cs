using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetAll;

internal sealed class GetAllCustomerCategoriesQueryHandler(ICategoryQueryRepository repository)
    : IQueryHandler<GetAllCustomerCategoriesQuery, IReadOnlyList<CustomerCategoryLookupResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerCategoryLookupResponse>>> Handle(
        GetAllCustomerCategoriesQuery request, CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        return Result.Success(await repository.GetAllCustomerCategoriesAsync(
            request.OnlyActive, term.Length == 0 ? null : term, cancellationToken));
    }
}
