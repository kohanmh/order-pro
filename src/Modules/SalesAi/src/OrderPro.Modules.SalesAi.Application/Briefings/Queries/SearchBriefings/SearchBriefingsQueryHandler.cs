using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.SearchBriefings;

internal sealed class SearchBriefingsQueryHandler(ISearchBriefingsQueryRepository repository)
    : IQueryHandler<SearchBriefingsQuery, SearchBriefingsResponse>
{
    private const int DefaultLimit = 20;

    public async Task<Result<SearchBriefingsResponse>> Handle(
        SearchBriefingsQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);
        var cursor = BriefingSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchBriefingsResponse>(SalesAiErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;
        List<SearchBriefingsRow> items = await repository.ReadAsync(search, cursor, limit, cancellationToken);

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        string? nextCursor = hasNextPage && items.Count > 0
            ? new BriefingSearchCursor(items[^1].CreatedAtUtc, items[^1].Id).Encode()
            : null;

        return new SearchBriefingsResponse(
            [.. items.Select(row => new SearchBriefingResponse(row.Id, row.Title))],
            nextCursor,
            hasNextPage);
    }


}
