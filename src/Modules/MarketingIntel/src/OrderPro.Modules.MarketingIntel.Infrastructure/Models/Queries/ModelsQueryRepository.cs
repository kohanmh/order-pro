using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.Models.Queries;
using OrderPro.Modules.MarketingIntel.Application.Models.Queries.GetModel;
using OrderPro.Modules.MarketingIntel.Application.Models.Queries.GetModels;
using OrderPro.Modules.MarketingIntel.Application.Models.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Models.Queries;

internal sealed class ModelsQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IModelsQueryRepository
{
    public async Task<GetModelRow?> GetModelAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                m.Id,
                m.Name,
                m.Version,
                m.Status,
                m.MetricsJson,
                m.FeatureSchemaJson,
                m.OwnerId,
                m.Notes,
                m.CreatedAtUtc
            FROM [marketingintel].[ModelRegistries] AS m
            WHERE m.Id = @Id;
            """;

        GetModelRow? row = await executor.QuerySingleOrDefaultAsync<GetModelRow>(
            QueryConsistency.Strong, "MarketingIntel.GetModel", sql, new { Id = id }, cancellationToken);
        return row;
    }

    public async Task<(int TotalCount, IReadOnlyList<GetModelsRow> Rows)> GetModelsAsync(string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [marketingintel].[ModelRegistries] AS m
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), m.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(m.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(m.Version) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(m.Status) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            """;
        var parameters = new
        {
            Search = search,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(
            QueryConsistency.Eventual, "MarketingIntel.GetModels.Count", $"SELECT COUNT(*) {fromSql};", parameters, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                m.Id,
                m.Name,
                m.Version,
                m.Status,
                m.CreatedAtUtc
            {fromSql}
            ORDER BY m.CreatedAtUtc DESC, m.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        IReadOnlyList<GetModelsRow> rows = await executor.QueryAsync<GetModelsRow>(
            QueryConsistency.Eventual, "MarketingIntel.GetModels", dataSql,
                parameters, cancellationToken);
        return (totalCount, rows);
    }
}
