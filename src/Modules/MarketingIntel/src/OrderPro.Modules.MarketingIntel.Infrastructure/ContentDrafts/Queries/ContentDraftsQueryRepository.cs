using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries;
using OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries.ListContentDrafts;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries;
using OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries.ListAdminContentDrafts;
using OrderPro.Modules.MarketingIntel.Application.ContentDrafts.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.ContentDrafts.Queries;

internal sealed class ContentDraftsQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IContentDraftsQueryRepository
{
    public async Task<(int TotalCount, IReadOnlyList<ListAdminContentDraftsRow> Rows)> ListAdminContentDraftsAsync(string? search, int page, int pageSize, bool hasUserMatch, Guid[] matchedUserIds, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [marketingintel].[ContentDrafts] AS d
            LEFT JOIN [marketingintel].[Campaigns] AS c ON c.Id = d.CampaignId
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), d.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(d.Title) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(d.Body) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(ISNULL(c.Title, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR CONVERT(nvarchar(36), d.CreatedBy) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), d.ApprovedBy) LIKE N'%' + @Search + N'%'
                    OR (@HasUserMatch = 1 AND (d.CreatedBy IN @UserIds OR d.ApprovedBy IN @UserIds))
                  )
            """;
        var parameters = new
        {
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(
            QueryConsistency.Eventual, "MarketingIntel.ListAdminContentDrafts.Count", $"SELECT COUNT(*) {fromSql};", parameters, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                d.Id,
                d.Title,
                d.Body,
                d.PolicyFlagsJson,
                d.Approved,
                d.CampaignId,
                c.Title AS CampaignTitle,
                d.CreatedBy,
                d.ApprovedBy,
                d.ApprovedAtUtc,
                d.CreatedAtUtc
            {fromSql}
            ORDER BY d.CreatedAtUtc DESC, d.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        IReadOnlyList<ListAdminContentDraftsRow> rows = await executor.QueryAsync<ListAdminContentDraftsRow>(
            QueryConsistency.Eventual, "MarketingIntel.ListAdminContentDrafts", dataSql,
                parameters, cancellationToken);
        return (totalCount, rows);
    }

    public Task<IReadOnlyList<ListedDraft>> ListDraftsAsync(Guid campaignId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Id, CampaignId, Title, CreatedAtUtc, Approved, ApprovedBy, ApprovedAtUtc
            FROM [marketingintel].[ContentDrafts]
            WHERE CampaignId = @CampaignId
            ORDER BY CreatedAtUtc DESC;
            """;
        return executor.QueryAsync<ListedDraft>(
            QueryConsistency.Eventual, "MarketingIntel.ListDrafts", sql, new { CampaignId = campaignId }, cancellationToken);
    }

    public Task<IReadOnlyList<OperationalRecord>> ListOperationalDraftsAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (200) Id, N'content' AS Kind, Title AS Label, CreatedAtUtc AS OccurredAtUtc
            FROM [marketingintel].[ContentDrafts]
            ORDER BY CreatedAtUtc DESC;
            """;
        return executor.QueryAsync<OperationalRecord>(
            QueryConsistency.Eventual, "MarketingIntel.ListOperationalDrafts", sql, null, cancellationToken);
    }
}
