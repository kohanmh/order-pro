using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;

internal sealed class GetStoresQueryHandler(IStoreQueryRepository repository)
    : IQueryHandler<GetStoresQuery, PaginatedResult<StoreItemResponse>>
{
    public async Task<Result<PaginatedResult<StoreItemResponse>>> Handle(
        GetStoresQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);

        (int totalCount, IReadOnlyList<StoreItemResponse> items) = await repository.GetStorePageAsync(request.CustomerId, request.SearchTerm, page, pageSize, cancellationToken);

        return new PaginatedResult<StoreItemResponse>([.. items], page, pageSize, totalCount);
    }
}
