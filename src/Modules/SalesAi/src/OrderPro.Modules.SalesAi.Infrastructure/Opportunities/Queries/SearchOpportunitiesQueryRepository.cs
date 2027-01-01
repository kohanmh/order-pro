using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.SearchOpportunities;

namespace OrderPro.Modules.SalesAi.Infrastructure.Opportunities.Queries;

internal sealed class SearchOpportunitiesQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : ISearchOpportunitiesQueryRepository
{
    public async Task<List<SearchOpportunitiesRow>> ReadAsync(string? search, OpportunitySearchCursor? cursor, int limit, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                o.Id,
                o.Title,
                o.CreatedAtUtc
            FROM [salesai].Opportunities AS o
            WHERE (@Search IS NULL OR LOWER(o.Title) LIKE N'%' + LOWER(@Search) + N'%')
              AND (
                    @CreatedAtUtc IS NULL
                    OR o.CreatedAtUtc < @CreatedAtUtc
                    OR (o.CreatedAtUtc = @CreatedAtUtc AND o.Id < @Id)
                  )
            ORDER BY o.CreatedAtUtc DESC, o.Id DESC
            OFFSET 0 ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var items = (await executor.QueryAsync<SearchOpportunitiesRow>(QueryConsistency.Eventual, "SalesAi.SearchOpportunities.QueryAsync",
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
