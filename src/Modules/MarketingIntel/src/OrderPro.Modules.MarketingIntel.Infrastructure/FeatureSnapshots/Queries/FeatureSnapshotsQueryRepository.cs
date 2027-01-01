using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries;
using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshot;
using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;
using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.ReadModels;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.FeatureSnapshots.Queries;

internal sealed class FeatureSnapshotsQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IFeatureSnapshotsQueryRepository
{
    public async Task<GetFeatureSnapshotRow?> GetFeatureSnapshotAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                s.Id,
                s.UserId,
                s.CustomerId,
                s.Version,
                s.ValuesJson,
                s.SnapshotAtUtc
            FROM [marketingintel].[FeatureSnapshots] AS s
            WHERE s.Id = @Id;
            """;

        GetFeatureSnapshotRow? row = await executor.QuerySingleOrDefaultAsync<GetFeatureSnapshotRow>(
            QueryConsistency.Strong, "MarketingIntel.GetFeatureSnapshot", sql, new { Id = id }, cancellationToken);
        return row;
    }

    public async Task<(int TotalCount, IReadOnlyList<GetFeatureSnapshotsRow> Rows)> GetFeatureSnapshotsAsync(string? search, int page, int pageSize, bool hasCustomerMatch, Guid[] matchedCustomerIds, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [marketingintel].[FeatureSnapshots] AS s
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.UserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.CustomerId) LIKE N'%' + @Search + N'%'
                    OR LOWER(s.Version) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasCustomerMatch = 1 AND s.CustomerId IN @CustomerIds)
                  )
            """;
        var parameters = new
        {
            Search = search,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(
            QueryConsistency.Eventual, "MarketingIntel.GetFeatureSnapshots.Count", $"SELECT COUNT(*) {fromSql};", parameters, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                s.Id,
                s.UserId,
                s.CustomerId,
                s.Version,
                s.SnapshotAtUtc
            {fromSql}
            ORDER BY s.SnapshotAtUtc DESC, s.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        IReadOnlyList<GetFeatureSnapshotsRow> rows = await executor.QueryAsync<GetFeatureSnapshotsRow>(
            QueryConsistency.Eventual, "MarketingIntel.GetFeatureSnapshots", dataSql,
                parameters, cancellationToken);
        return (totalCount, rows);
    }
}
