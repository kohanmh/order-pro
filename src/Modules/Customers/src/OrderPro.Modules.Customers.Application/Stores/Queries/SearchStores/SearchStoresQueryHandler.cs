using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;

internal sealed class SearchStoresQueryHandler(IStoreQueryRepository repository)
    : IQueryHandler<SearchStoresQuery, SearchStoresResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchStoresResponse>> Handle(
        SearchStoresQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = StoreSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchStoresResponse>(StoreErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;
        Guid? customerId = request.CustomerId is Guid id && id != Guid.Empty ? id : null;

        var items = (await repository.SearchStoresAsync(customerId, search, request.All ? null : cursor?.CreatedAt, request.All ? null : cursor?.Id, request.All ? MaxLimit : limit + 1, cancellationToken))
            .ToList();

        if (request.All)
        {
            return new SearchStoresResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        StoreSearchRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new StoreSearchCursor(last.CreatedAt, last.Id).Encode()
            : null;

        return new SearchStoresResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchStoreResponse Map(StoreSearchRow row) => new(row.Id, row.Name);
}
