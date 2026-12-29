using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.List;

internal sealed class GetStoreCategoriesQueryHandler(ICategoryQueryRepository repository)
    : IQueryHandler<GetStoreCategoriesQuery, PaginatedResult<StoreCategoryItemResponse>>
{
    public async Task<Result<PaginatedResult<StoreCategoryItemResponse>>> Handle(
        GetStoreCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        (int totalCount, IReadOnlyList<StoreCategoryItemResponse> items) = await repository.GetStoreCategoryPageAsync(term, page, pageSize, cancellationToken);

        var pagedData = new PaginatedResult<StoreCategoryItemResponse>(
            [.. items], page, pageSize, totalCount);

        return pagedData;
    }
}
