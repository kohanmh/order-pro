using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.SearchVisitors;

internal sealed class SearchVisitorsQueryHandler(
    IVisitorQueryRepository queries,
    IUserDirectoryClient users)
    : IQueryHandler<SearchVisitorsQuery, SearchVisitorsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchVisitorsResponse>> Handle(
        SearchVisitorsQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = VisitorSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchVisitorsResponse>(FieldSalesErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        List<VisitorRow> items = await queries.SearchVisitorsAsync(request, search, cursor, request.All ? MaxLimit : limit + 1, cancellationToken);

        Guid[] userIds = [.. items.Select(row => row.UserId).Distinct()];
        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            userIds,
            request.AccessToken,
            cancellationToken);

        if (request.All)
        {
            return new SearchVisitorsResponse(items.Select(row => Map(row, userNames)).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        VisitorRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new VisitorSearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new SearchVisitorsResponse(items.Select(row => Map(row, userNames)).ToList(), nextCursor, hasNextPage);
    }

    private static SearchVisitorResponse Map(
        VisitorRow row,
        IReadOnlyDictionary<Guid, string> userNames)
    {
        if (userNames.TryGetValue(row.UserId, out string? name) && !string.IsNullOrWhiteSpace(name))
        {
            return new SearchVisitorResponse(row.Id, name.Trim());
        }

        return new SearchVisitorResponse(row.Id, row.Code);
    }


}
