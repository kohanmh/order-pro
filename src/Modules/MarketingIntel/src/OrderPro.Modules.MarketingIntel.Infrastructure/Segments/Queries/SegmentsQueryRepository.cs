using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries.ListSegments;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegment;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegments;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries.SearchAdminSegments;
using OrderPro.Modules.MarketingIntel.Application.Segments.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Segments.Queries;

internal sealed class SegmentsQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : ISegmentsQueryRepository
{
    public async Task<GetAdminSegmentRow?> GetAdminSegmentAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                s.Id,
                s.Name,
                s.Description,
                s.OwnerId,
                s.Version,
                s.RuleJson,
                s.IsActive,
                s.CreatedAtUtc,
                s.UpdatedAtUtc
            FROM [marketingintel].[Segments] AS s
            WHERE s.Id = @Id;
            """;

        GetAdminSegmentRow? row = await executor.QuerySingleOrDefaultAsync<GetAdminSegmentRow>(
            QueryConsistency.Strong, "MarketingIntel.GetAdminSegment", sql, new { Id = id }, cancellationToken);
        return row;
    }

    public async Task<(int TotalCount, IReadOnlyList<GetAdminSegmentsRow> Rows)> GetAdminSegmentsAsync(string? search, int page, int pageSize, bool hasUserMatch, Guid[] matchedUserIds, CancellationToken cancellationToken)
    {
        const string filters =
            """
            FROM [marketingintel].[Segments] AS s
            WHERE (
                    @Search IS NULL
                    OR LOWER(s.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.OwnerId) LIKE N'%' + @Search + N'%'
                    OR (@HasUserMatch = 1 AND s.OwnerId IN @UserIds)
                  )
            """;
        var filter = new
        {
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty]
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(
            QueryConsistency.Eventual, "MarketingIntel.GetAdminSegments.Count", $"SELECT COUNT(*) {filters};",
                filter, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                s.Id,
                s.Name,
                s.OwnerId,
                s.Version,
                s.IsActive,
                s.CreatedAtUtc
            {filters}
            ORDER BY s.CreatedAtUtc DESC, s.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        IReadOnlyList<GetAdminSegmentsRow> rows = await executor.QueryAsync<GetAdminSegmentsRow>(
            QueryConsistency.Eventual, "MarketingIntel.GetAdminSegments", dataSql,
                new
                {
                    filter.Search,
                    filter.HasUserMatch,
                    filter.UserIds,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                }, cancellationToken);
        return (totalCount, rows);
    }

    public async Task<IReadOnlyList<SearchAdminSegmentsRow>> SearchAdminSegmentsAsync(string? search, DateTime? createdAtUtc, Guid? cursorId, int take, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                s.Id,
                s.Name,
                s.CreatedAtUtc
            FROM [marketingintel].[Segments] AS s
            WHERE s.IsActive = 1
              AND (@Search IS NULL OR LOWER(s.Name) LIKE N'%' + LOWER(@Search) + N'%')
              AND (
                    @CreatedAtUtc IS NULL
                    OR s.CreatedAtUtc < @CreatedAtUtc
                    OR (s.CreatedAtUtc = @CreatedAtUtc AND s.Id < @Id)
                  )
            ORDER BY s.CreatedAtUtc DESC, s.Id DESC
            OFFSET 0 ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        IReadOnlyList<SearchAdminSegmentsRow> items = await executor.QueryAsync<SearchAdminSegmentsRow>(
            QueryConsistency.Eventual, "MarketingIntel.SearchAdminSegments", sql,
                new
                {
                    Search = search,
                    CreatedAtUtc = createdAtUtc,
                    Id = cursorId,
                    Take = take
                }, cancellationToken);
        return items;
    }

    public Task<IReadOnlyList<ListedSegment>> ListSegmentsAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Id, Name, RuleJson AS QueryDefinition, CreatedAtUtc FROM [marketingintel].[Segments] ORDER BY Name;
            """;
        return executor.QueryAsync<ListedSegment>(
            QueryConsistency.Eventual, "MarketingIntel.ListSegments", sql, null, cancellationToken);
    }
}
