using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetAll;

internal sealed class GetAllStoreCategoriesQueryHandler(ICategoryQueryRepository repository)
    : IQueryHandler<GetAllStoreCategoriesQuery, StoreCategorySearchResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<StoreCategorySearchResponse>> Handle(
        GetAllStoreCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = StoreCategorySearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<StoreCategorySearchResponse>(StoreCategoryErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        var items = (await repository.SearchStoreCategoriesAsync(search, request.All ? null : cursor?.CreatedAt, request.All ? null : cursor?.Id, request.All ? MaxLimit : limit + 1, cancellationToken))
            .ToList();

        if (request.All)
        {
            return new StoreCategorySearchResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        StoreCategorySearchRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new StoreCategorySearchCursor(last.CreatedAt, last.Id).Encode()
            : null;

        return new StoreCategorySearchResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static StoreCategoryLookupResponse Map(StoreCategorySearchRow row) => new(row.Id, row.Name);
}
