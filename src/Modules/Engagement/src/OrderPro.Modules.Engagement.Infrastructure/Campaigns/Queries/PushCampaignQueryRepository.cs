using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Engagement.Application.Campaigns.Queries;
using OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;

namespace OrderPro.Modules.Engagement.Infrastructure.Campaigns.Queries;

internal sealed class PushCampaignQueryRepository(IDapperQueryExecutor<EngagementQueryModule> executor) : IPushCampaignQueryRepository
{
    public Task<PushCampaignAdminRow?> GetDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                c.Id,
                c.Title,
                c.AudienceKind,
                c.MediaKind,
                c.Status,
                c.RecipientCount,
                c.SubscriptionCount,
                c.SentCount,
                c.FailedCount,
                c.CreatedAtUtc,
                c.RowVersion
            FROM [engagement].PushCampaigns AS c
            WHERE c.Id = @Id;
            """;

        return executor.QuerySingleOrDefaultAsync<PushCampaignAdminRow>(QueryConsistency.Strong, "engagement.Campaign.Detail", sql, new { Id = id }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<PushCampaignAdminRow> Items)> GetPageAsync(string term, int page, int pageSize, string? status, DateTime? createdFromUtc, DateTime? createdToUtc, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [engagement].PushCampaigns AS c
            WHERE (@Search IS NULL OR @Search = '' OR c.Title LIKE '%' + @Search + '%')
              AND (@Status IS NULL OR c.Status = @Status)
              AND (@CreatedFromUtc IS NULL OR c.CreatedAtUtc >= @CreatedFromUtc)
              AND (@CreatedToUtc IS NULL OR c.CreatedAtUtc < DATEADD(day, 1, @CreatedToUtc))
            """;


        string dataSql =
            $"""
            SELECT
                c.Id,
                c.Title,
                c.AudienceKind,
                c.MediaKind,
                c.Status,
                c.RecipientCount,
                c.SubscriptionCount,
                c.SentCount,
                c.FailedCount,
                c.CreatedAtUtc,
                c.RowVersion
            {baseSql}
            ORDER BY c.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;


        return executor.QueryPageAsync<PushCampaignAdminRow>(QueryConsistency.Eventual, "engagement.Campaign.Page",
            $"SELECT COUNT(*) {baseSql};\n{dataSql}", new { Search = term, Status = status, CreatedFromUtc = createdFromUtc, CreatedToUtc = createdToUtc, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }

    public Task<CampaignAudienceRow?> GetAudienceAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT c.Id, c.AudienceKind, c.AudienceSpecification
            FROM [engagement].PushCampaigns AS c
            WHERE c.Id = @Id;
            """;

        return executor.QuerySingleOrDefaultAsync<CampaignAudienceRow>(QueryConsistency.Strong, "engagement.Campaign.Audience", sql, new { Id = id }, cancellationToken);
    }
}