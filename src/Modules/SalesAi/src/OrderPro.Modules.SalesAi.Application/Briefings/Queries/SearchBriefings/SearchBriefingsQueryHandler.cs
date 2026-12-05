using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.SearchBriefings;

internal sealed class SearchBriefingsQueryHandler(IDbConnectionFactory dbConnectionFactory)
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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                b.Id,
                b.Title,
                b.CreatedAtUtc
            FROM [salesai].Briefings AS b
            WHERE (@Search IS NULL OR LOWER(b.Title) LIKE N'%' + LOWER(@Search) + N'%')
              AND (
                    @CreatedAtUtc IS NULL
                    OR b.CreatedAtUtc < @CreatedAtUtc
                    OR (b.CreatedAtUtc = @CreatedAtUtc AND b.Id < @Id)
                  )
            ORDER BY b.CreatedAtUtc DESC, b.Id DESC
            OFFSET 0 ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        List<Row> items = (await connection.QueryAsync<Row>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    cursor?.CreatedAtUtc,
                    cursor?.Id,
                    Take = limit + 1
                },
                cancellationToken: cancellationToken))).AsList();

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

    private sealed record Row(Guid Id, string Title, DateTime CreatedAtUtc);
}
