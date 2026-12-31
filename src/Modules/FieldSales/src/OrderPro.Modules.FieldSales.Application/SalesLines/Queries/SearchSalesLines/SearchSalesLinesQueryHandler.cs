using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.FieldSales.Application.SalesLines.Queries.SearchSalesLines;

internal sealed class SearchSalesLinesQueryHandler(ISalesLineQueryRepository queries)
    : IQueryHandler<SearchSalesLinesQuery, SearchSalesLinesResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchSalesLinesResponse>> Handle(
        SearchSalesLinesQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = SalesLineSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchSalesLinesResponse>(FieldSalesErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        List<SalesLineRow> items = await queries.SearchSalesLinesAsync(request, search, cursor, request.All ? MaxLimit : limit + 1, cancellationToken);

        if (request.All)
        {
            return new SearchSalesLinesResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        SalesLineRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new SalesLineSearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new SearchSalesLinesResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchSalesLineResponse Map(SalesLineRow row) => new(row.Id, row.Name);


}
