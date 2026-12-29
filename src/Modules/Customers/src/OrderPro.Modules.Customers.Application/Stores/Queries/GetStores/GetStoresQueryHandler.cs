using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;

internal sealed class GetStoresQueryHandler(IStoreQueryRepository repository)
    : IQueryHandler<GetStoresQuery, PaginatedResult<StoreItemResponse>>
{
    public async Task<Result<PaginatedResult<StoreItemResponse>>> Handle(
        GetStoresQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        (int totalCount, IReadOnlyList<StoreItemResponse> items) = await repository.GetStorePageAsync(request.CustomerId, term, page, pageSize, cancellationToken);

        return new PaginatedResult<StoreItemResponse>([.. items], page, pageSize, totalCount);
    }
}
