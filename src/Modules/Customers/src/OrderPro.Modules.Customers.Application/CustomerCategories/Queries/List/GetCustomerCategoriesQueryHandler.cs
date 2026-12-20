using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.List;

internal sealed class GetCustomerCategoriesQueryHandler(ICategoryQueryRepository repository)
    : IQueryHandler<GetCustomerCategoriesQuery, PaginatedResult<CustomerCategoryItemResponse>>
{
    public async Task<Result<PaginatedResult<CustomerCategoryItemResponse>>> Handle(
        GetCustomerCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);

        (int totalCount, IReadOnlyList<CustomerCategoryListRow> rows) = await repository.GetCustomerCategoryPageAsync(request.SearchTerm, page, pageSize, cancellationToken);

        List<CustomerCategoryItemResponse> items =
        [
            .. rows.Select(x => new CustomerCategoryItemResponse(x.Id,x.Name,x.Slug,x.IsActive, x.Color))
        ];

        var pagedData = new PaginatedResult<CustomerCategoryItemResponse>(items, page, pageSize, totalCount);

        return pagedData;
    }
}
