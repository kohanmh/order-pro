using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.CampaignAssignments.Queries;
using OrderPro.Modules.MarketingIntel.Application.CampaignAssignments.ReadModels;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignAssignments;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.CampaignAssignments.Queries;

internal sealed class CampaignAssignmentsQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : ICampaignAssignmentsQueryRepository
{
    public async Task<IReadOnlyList<ListOperationalCampaignAssignmentsRow>> ListOperationalCampaignAssignmentsAsync(string? search, bool hasUserMatch, bool hasCustomerMatch, Guid[] matchedUserIds, Guid[] matchedCustomerIds, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (200)
                a.Id,
                a.UserId,
                a.CreatedAtUtc
            FROM [marketingintel].[CampaignAssignments] AS a
            LEFT JOIN [marketingintel].[Campaigns] AS c ON c.Id = a.CampaignId
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), a.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), a.UserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), a.CampaignId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), a.CustomerId) LIKE N'%' + @Search + N'%'
                    OR LOWER(ISNULL(c.Title, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(ISNULL(a.AssignmentKey, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND a.UserId IN @UserIds)
                    OR (@HasCustomerMatch = 1 AND a.CustomerId IN @CustomerIds)
                  )
            ORDER BY a.CreatedAtUtc DESC, a.Id DESC;
            """;

        IReadOnlyList<ListOperationalCampaignAssignmentsRow> rows = await executor.QueryAsync<ListOperationalCampaignAssignmentsRow>(
            QueryConsistency.Eventual, "MarketingIntel.ListOperationalCampaignAssignments", sql,
                new
                {
                    Search = search,
                    HasUserMatch = hasUserMatch ? 1 : 0,
                    UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
                    HasCustomerMatch = hasCustomerMatch ? 1 : 0,
                    CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty]
                }, cancellationToken);
        return rows;
    }
}
