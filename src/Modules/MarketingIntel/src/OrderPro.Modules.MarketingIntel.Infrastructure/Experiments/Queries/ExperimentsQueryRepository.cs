using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.Experiments.Queries;
using OrderPro.Modules.MarketingIntel.Application.Experiments.Queries.ListExperiments;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Experiments.Queries;

internal sealed class ExperimentsQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IExperimentsQueryRepository
{
    public async Task<IReadOnlyList<ListedName>> ListExperimentsAsync(string? search, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                e.Id,
                e.Name
            FROM [marketingintel].[Experiments] AS e
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), e.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(e.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(e.Status) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(e.Hypothesis) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY e.Name, e.Id;
            """;

        IReadOnlyList<ListedName> rows = await executor.QueryAsync<ListedName>(
            QueryConsistency.Eventual, "MarketingIntel.ListExperiments", sql, new { Search = search }, cancellationToken);
        return rows;
    }
}
