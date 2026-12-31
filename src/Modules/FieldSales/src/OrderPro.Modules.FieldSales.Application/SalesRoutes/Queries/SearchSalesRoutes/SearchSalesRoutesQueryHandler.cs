using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.SearchSalesRoutes;

internal sealed class SearchSalesRoutesQueryHandler(ISalesRouteQueryRepository queries)
    : IQueryHandler<SearchSalesRoutesQuery, SearchSalesRoutesResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchSalesRoutesResponse>> Handle(
        SearchSalesRoutesQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = SalesRouteSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchSalesRoutesResponse>(FieldSalesErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        List<RouteRow> items = await queries.SearchSalesRoutesAsync(request, search, cursor, request.All ? MaxLimit : limit + 1, cancellationToken);

        if (request.All)
        {
            return new SearchSalesRoutesResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        RouteRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new SalesRouteSearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new SearchSalesRoutesResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchSalesRouteResponse Map(RouteRow row) => new(row.Id, row.Name);


}
