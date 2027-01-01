using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.SearchOpportunities;

internal sealed class SearchOpportunitiesQueryHandler(ISearchOpportunitiesQueryRepository repository)
    : IQueryHandler<SearchOpportunitiesQuery, SearchOpportunitiesResponse>
{
    private const int DefaultLimit = 20;

    public async Task<Result<SearchOpportunitiesResponse>> Handle(
        SearchOpportunitiesQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);
        var cursor = OpportunitySearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchOpportunitiesResponse>(SalesAiErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;
        List<SearchOpportunitiesRow> items = await repository.ReadAsync(search, cursor, limit, cancellationToken);

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        string? nextCursor = hasNextPage && items.Count > 0
            ? new OpportunitySearchCursor(items[^1].CreatedAtUtc, items[^1].Id).Encode()
            : null;

        return new SearchOpportunitiesResponse(
            [.. items.Select(row => new SearchOpportunityResponse(row.Id, row.Title))],
            nextCursor,
            hasNextPage);
    }


}
