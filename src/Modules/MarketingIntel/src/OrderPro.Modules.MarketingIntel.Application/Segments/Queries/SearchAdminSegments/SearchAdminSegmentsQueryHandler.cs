using OrderPro.Modules.MarketingIntel.Application.Segments.Queries;
using OrderPro.Modules.MarketingIntel.Application.Segments.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.SearchAdminSegments;

internal sealed class SearchAdminSegmentsQueryHandler(ISegmentsQueryRepository queries)
    : IQueryHandler<SearchAdminSegmentsQuery, SearchAdminSegmentsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchAdminSegmentsResponse>> Handle(
        SearchAdminSegmentsQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);
        var cursor = SegmentSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchAdminSegmentsResponse>(MarketingIntelErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        IReadOnlyList<SearchAdminSegmentsRow> items = await queries.SearchAdminSegmentsAsync(search, request.All ? null : cursor?.CreatedAtUtc, request.All ? null : cursor?.Id, request.All ? MaxLimit : limit + 1, cancellationToken);

        if (request.All)
        {
            return new SearchAdminSegmentsResponse(
                [.. items.Select(row => new SearchAdminSegmentResponse(row.Id, row.Name))],
                null,
                false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items = items.Take(items.Count - 1).ToArray();
        }

        string? nextCursor = hasNextPage && items.Count > 0
            ? new SegmentSearchCursor(items[^1].CreatedAtUtc, items[^1].Id).Encode()
            : null;

        return new SearchAdminSegmentsResponse(
            [.. items.Select(row => new SearchAdminSegmentResponse(row.Id, row.Name))],
            nextCursor,
            hasNextPage);
    }
}
