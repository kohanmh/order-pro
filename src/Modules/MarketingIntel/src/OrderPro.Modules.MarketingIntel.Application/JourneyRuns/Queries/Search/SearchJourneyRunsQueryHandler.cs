using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.Search;

internal sealed class SearchJourneyRunsQueryHandler(IJourneyRunsQueryRepository queries)
    : IQueryHandler<SearchJourneyRunsQuery, SearchJourneyRunsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchJourneyRunsResponse>> Handle(
        SearchJourneyRunsQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);
        var cursor = JourneyRunSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchJourneyRunsResponse>(MarketingIntelErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        IReadOnlyList<SearchJourneyRunsRow> items = await queries.SearchJourneyRunsAsync(search, request.All ? null : cursor?.CreatedAtUtc, request.All ? null : cursor?.Id, request.All ? MaxLimit : limit + 1, cancellationToken);

        if (request.All)
        {
            return new SearchJourneyRunsResponse(
                [.. items.Select(row => new SearchJourneyRunResponse(row.Id, row.Name))],
                null,
                false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items = items.Take(items.Count - 1).ToArray();
        }

        string? nextCursor = hasNextPage && items.Count > 0
            ? new JourneyRunSearchCursor(items[^1].CreatedAtUtc, items[^1].Id).Encode()
            : null;

        return new SearchJourneyRunsResponse(
            [.. items.Select(row => new SearchJourneyRunResponse(row.Id, row.Name))],
            nextCursor,
            hasNextPage);
    }
}
