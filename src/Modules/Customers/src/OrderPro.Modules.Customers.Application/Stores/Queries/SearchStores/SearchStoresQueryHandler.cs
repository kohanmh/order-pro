using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;

internal sealed class SearchStoresQueryHandler(IStoreQueryRepository repository, ICustomerSearchScope authorization)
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

        Result<CustomerSearchScope> access = await authorization.ResolveAsync(request.UserId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<SearchStoresResponse>(access.Error);
        }

        var items = (await repository.SearchStoresAsync(access.Value, customerId, search, request.All ? null : cursor?.CreatedAt, request.All ? null : cursor?.Id, request.All ? MaxLimit : limit + 1, cancellationToken))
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
