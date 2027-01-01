using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries;
using OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.ListWebhooks;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Webhooks.Queries;

internal sealed class WebhooksQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IWebhooksQueryRepository
{
    public async Task<IReadOnlyList<ListedWebhook>> ListWebhooksAsync(string? search, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                w.Id,
                w.Name,
                w.Url AS Destination,
                w.IsActive
            FROM [marketingintel].[OutboundWebhooks] AS w
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), w.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(w.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(w.Url) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY w.Name, w.Id;
            """;

        IReadOnlyList<ListedWebhook> rows = await executor.QueryAsync<ListedWebhook>(
            QueryConsistency.Eventual, "MarketingIntel.ListWebhooks", sql, new { Search = search }, cancellationToken);
        return rows;
    }

    public Task<ListedWebhook?> GetWebhookAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Id, Name, Url AS Destination, IsActive FROM [marketingintel].[OutboundWebhooks] WHERE Id = @Id;
            """;
        return executor.QuerySingleOrDefaultAsync<ListedWebhook>(
            QueryConsistency.Strong, "MarketingIntel.GetWebhook", sql, new { Id = id }, cancellationToken);
    }

    public Task<IReadOnlyList<OperationalRecord>> ListOperationalWebhooksAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Id, N'webhooks' AS Kind, Name AS Label, CreatedAtUtc AS OccurredAtUtc
            FROM [marketingintel].[OutboundWebhooks]
            ORDER BY Name;
            """;
        return executor.QueryAsync<OperationalRecord>(
            QueryConsistency.Eventual, "MarketingIntel.ListOperationalWebhooks", sql, null, cancellationToken);
    }
}
