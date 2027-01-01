using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.Audit.Queries;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Audit.Queries;

internal sealed class AuditQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IAuditQueryRepository
{
    public async Task<IReadOnlyList<ListedAudit>> ListAuditAsync(string? search, int take, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (@Take)
                a.Id,
                a.ActorId,
                a.Action,
                a.Subject,
                a.OccurredAtUtc
            FROM [marketingintel].[AuditLogs] AS a
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), a.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), a.ActorId) LIKE N'%' + @Search + N'%'
                    OR LOWER(a.Action) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(a.Subject) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY a.OccurredAtUtc DESC, a.Id DESC;
            """;

        IReadOnlyList<ListedAudit> rows = await executor.QueryAsync<ListedAudit>(
            QueryConsistency.Eventual, "MarketingIntel.ListAudit", sql, new { Take = take, Search = search }, cancellationToken);
        return rows;
    }
}
