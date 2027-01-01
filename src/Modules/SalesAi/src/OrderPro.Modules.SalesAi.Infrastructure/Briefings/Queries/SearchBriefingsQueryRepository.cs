using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Briefings.Queries.SearchBriefings;

namespace OrderPro.Modules.SalesAi.Infrastructure.Briefings.Queries;

internal sealed class SearchBriefingsQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : ISearchBriefingsQueryRepository
{
    public async Task<List<SearchBriefingsRow>> ReadAsync(string? search, BriefingSearchCursor? cursor, int limit, CancellationToken cancellationToken)
    {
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

        var items = (await executor.QueryAsync<SearchBriefingsRow>(QueryConsistency.Eventual, "SalesAi.SearchBriefings.QueryAsync",
                sql,
                new
                {
                    Search = search,
                    cursor?.CreatedAtUtc,
                    cursor?.Id,
                    Take = limit + 1
                }, cancellationToken)).ToList();
        return items;
    }
}
