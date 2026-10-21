using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.Search;

internal sealed class SearchJourneyRunsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchJourneyRunsQuery, SearchJourneyRunsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchJourneyRunsResponse>> Handle(
        SearchJourneyRunsQuery request,
        CancellationToken cancellationToken)
    {
        int limit = request.Limit <= 0 ? DefaultLimit : Math.Min(request.Limit, MaxLimit);
        var cursor = JourneyRunSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchJourneyRunsResponse>(MarketingIntelErrors.InvalidCursor);
        }

        string? search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        if (search is { Length: > 100 })
        {
            search = search[..100];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                r.Id,
                COALESCE(j.Name, r.Step) AS Name,
                r.CreatedAtUtc
            FROM [marketingintel].[JourneyRuns] AS r
            LEFT JOIN [marketingintel].[Journeys] AS j ON j.Id = r.JourneyId
            WHERE (
                    @Search IS NULL
                    OR LOWER(COALESCE(j.Name, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(r.Step) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(r.Status) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CreatedAtUtc IS NULL
                    OR r.CreatedAtUtc < @CreatedAtUtc
                    OR (r.CreatedAtUtc = @CreatedAtUtc AND r.Id < @Id)
                  )
            ORDER BY r.CreatedAtUtc DESC, r.Id DESC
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
            return new SearchJourneyRunsResponse(
                [.. items.Select(row => new SearchJourneyRunResponse(row.Id, row.Name))],
                null,
                false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        string? nextCursor = hasNextPage && items.Count > 0
            ? new JourneyRunSearchCursor(items[^1].CreatedAtUtc, items[^1].Id).Encode()
            : null;

        return new SearchJourneyRunsResponse(
            [.. items.Select(row => new SearchJourneyRunResponse(row.Id, row.Name))],
            nextCursor,
            hasNextPage);
    }

    private sealed record Row(Guid Id, string Name, DateTime CreatedAtUtc);
}
