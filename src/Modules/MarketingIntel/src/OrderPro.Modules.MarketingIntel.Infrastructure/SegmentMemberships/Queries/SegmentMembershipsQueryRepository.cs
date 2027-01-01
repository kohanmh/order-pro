using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries;
using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetAdminSegmentMemberships;
using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetSegmentMembership;
using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.ListSegmentMembers;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.SegmentMemberships.Queries;

internal sealed class SegmentMembershipsQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : ISegmentMembershipsQueryRepository
{
    public async Task<(int TotalCount, IReadOnlyList<AdminSegmentMembershipItemResponse> Rows)> GetAdminSegmentMembershipsAsync(string? search, int page, int pageSize, bool hasUserMatch, bool hasCustomerMatch, Guid[] matchedUserIds, Guid[] matchedCustomerIds, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [marketingintel].[SegmentMemberships] AS m
            LEFT JOIN [marketingintel].[Segments] AS s ON s.Id = m.SegmentId
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), m.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), m.SegmentId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), m.UserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), m.CustomerId) LIKE N'%' + @Search + N'%'
                    OR LOWER(m.Reason) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(ISNULL(s.Name, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND m.UserId IN @UserIds)
                    OR (@HasCustomerMatch = 1 AND m.CustomerId IN @CustomerIds)
                  )
            """;
        var parameters = new
        {
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(
            QueryConsistency.Eventual, "MarketingIntel.GetAdminSegmentMemberships.Count", $"SELECT COUNT(*) {fromSql};", parameters, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                m.Id,
                m.SegmentId,
                m.UserId,
                m.CustomerId,
                m.Reason,
                m.AddedAtUtc,
                m.AddedAtUtc AS ValidFromUtc,
                m.ValidToUtc
            {fromSql}
            ORDER BY m.AddedAtUtc DESC, m.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        IReadOnlyList<AdminSegmentMembershipItemResponse> items = await executor.QueryAsync<AdminSegmentMembershipItemResponse>(
            QueryConsistency.Eventual, "MarketingIntel.GetAdminSegmentMemberships", dataSql,
                parameters, cancellationToken);
        return (totalCount, items);
    }

    public async Task<SegmentMembershipResponse?> GetSegmentMembershipAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                m.Id,
                m.SegmentId,
                m.UserId,
                m.CustomerId,
                m.Reason,
                m.AddedAtUtc,
                m.AddedAtUtc AS ValidFromUtc,
                m.ValidToUtc
            FROM [marketingintel].[SegmentMemberships] AS m
            WHERE m.Id = @Id;
            """;

        SegmentMembershipResponse? row = await executor.QuerySingleOrDefaultAsync<SegmentMembershipResponse>(
            QueryConsistency.Strong, "MarketingIntel.GetSegmentMembership", sql, new { Id = id }, cancellationToken);
        return row;
    }

    public async Task<IReadOnlyList<Guid>?> ListSegmentMembersAsync(Guid requestedSegmentId, CancellationToken cancellationToken)
    {
        const string existsSql =
            """
            SELECT TOP (1) s.Id
            FROM [marketingintel].[Segments] AS s
            WHERE s.Id = @SegmentId;
            """;

        Guid? segmentId = await executor.QuerySingleOrDefaultAsync<Guid?>(
            QueryConsistency.Strong, "MarketingIntel.ListSegmentMembers.Exists", existsSql,
                new { SegmentId = requestedSegmentId }, cancellationToken);
        if (segmentId is null)
        {
            return null;
        }

        const string sql =
            """
            SELECT m.UserId
            FROM [marketingintel].[SegmentMemberships] AS m
            WHERE m.SegmentId = @SegmentId
            ORDER BY m.AddedAtUtc DESC, m.Id DESC;
            """;

        IReadOnlyList<Guid> userIds = await executor.QueryAsync<Guid>(
            QueryConsistency.Strong, "MarketingIntel.ListSegmentMembers", sql,
                new { SegmentId = requestedSegmentId }, cancellationToken);
        return userIds;
    }

    public Task<IReadOnlyList<Guid>> ListSegmentIdsForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT SegmentId FROM [marketingintel].[SegmentMemberships] WHERE UserId = @UserId;
            """;
        return executor.QueryAsync<Guid>(
            QueryConsistency.Strong, "MarketingIntel.ListSegmentIdsForUser", sql, new { UserId = userId }, cancellationToken);
    }

    public Task<IReadOnlyList<OperationalRecord>> ListOperationalMembershipsAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (200) Id, N'segment-memberships' AS Kind, LOWER(CONVERT(nvarchar(36), UserId)) AS Label, AddedAtUtc AS OccurredAtUtc
            FROM [marketingintel].[SegmentMemberships]
            ORDER BY AddedAtUtc DESC;
            """;
        return executor.QueryAsync<OperationalRecord>(
            QueryConsistency.Eventual, "MarketingIntel.ListOperationalMemberships", sql, null, cancellationToken);
    }
}
