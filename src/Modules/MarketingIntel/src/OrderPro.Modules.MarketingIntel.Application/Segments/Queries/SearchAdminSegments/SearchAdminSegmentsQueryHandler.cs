using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.SearchAdminSegments;

internal sealed class SearchAdminSegmentsQueryHandler(IDbConnectionFactory dbConnectionFactory)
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                s.Id,
                s.Name,
                s.CreatedAtUtc
            FROM [marketingintel].[Segments] AS s
            WHERE s.IsActive = 1
              AND (@Search IS NULL OR LOWER(s.Name) LIKE N'%' + LOWER(@Search) + N'%')
              AND (
                    @CreatedAtUtc IS NULL
                    OR s.CreatedAtUtc < @CreatedAtUtc
                    OR (s.CreatedAtUtc = @CreatedAtUtc AND s.Id < @Id)
                  )
            ORDER BY s.CreatedAtUtc DESC, s.Id DESC
            OFFSET 0 ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        List<Row> items = (await connection.QueryAsync<Row>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    CreatedAtUtc = request.All ? null : cursor?.CreatedAtUtc,
                    Id = request.All ? null : cursor?.Id,
                    Take = request.All ? MaxLimit : limit + 1
                },
                cancellationToken: cancellationToken))).AsList();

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
            items.RemoveAt(items.Count - 1);
        }

        string? nextCursor = hasNextPage && items.Count > 0
            ? new SegmentSearchCursor(items[^1].CreatedAtUtc, items[^1].Id).Encode()
            : null;

        return new SearchAdminSegmentsResponse(
            [.. items.Select(row => new SearchAdminSegmentResponse(row.Id, row.Name))],
            nextCursor,
            hasNextPage);
    }

    private sealed record Row(Guid Id, string Name, DateTime CreatedAtUtc);
}
