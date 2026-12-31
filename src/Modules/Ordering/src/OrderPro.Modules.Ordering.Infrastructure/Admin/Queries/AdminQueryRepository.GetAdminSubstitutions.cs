using OrderPro.Modules.Ordering.Application.Shipments;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminSubstitutions;


namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public async Task<(int totalCount, IReadOnlyList<ProductSubstitutionResponse> rows)> GetAdminSubstitutionsAsync(string? search, bool hasProductMatch, Guid[] matchedProductIds, bool hasStatusMatch, string[] matchedStatuses, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [ordering].ProductSubstitutions AS s
            LEFT JOIN [ordering].OrderLines AS l ON l.Id = s.OrderLineId
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.OrderLineId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.SubstituteProductId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(20), s.Status) LIKE N'%' + @Search + N'%'
                    OR ISNULL(s.Reason, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.ProductNameSnapshot, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.ProductSkuSnapshot, N'') LIKE N'%' + @Search + N'%'
                    OR (@HasProductMatch = 1 AND s.SubstituteProductId IN @ProductIds)
                    OR (@HasStatusMatch = 1 AND s.Status IN @Statuses)
                  )
            """;
        var filterParameters = new
        {
            Search = search,
            HasProductMatch = hasProductMatch ? 1 : 0,
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty],
            HasStatusMatch = hasStatusMatch ? 1 : 0,
            Statuses = hasStatusMatch ? matchedStatuses : [string.Empty]
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "ordering.admin.getadminsubstitutions.count",
            $"SELECT COUNT(*) {baseSql};",
            filterParameters, cancellationToken);
        string sql =
            $"""
            SELECT
                s.Id,
                s.OrderLineId,
                s.SubstituteProductId,
                s.Quantity,
                s.UnitPriceMinorUnits,
                s.Status,
                s.Reason
            {baseSql}
            ORDER BY s.CreatedAtUtc DESC, s.Id DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        IReadOnlyList<ProductSubstitutionResponse> rows = await executor.QueryAsync<ProductSubstitutionResponse>(QueryConsistency.Strong, "ordering.admin.getadminsubstitutions.page",
                sql,
                new
                {
                    filterParameters.Search,
                    filterParameters.HasProductMatch,
                    filterParameters.ProductIds,
                    filterParameters.HasStatusMatch,
                    filterParameters.Statuses,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                }, cancellationToken);
        return (totalCount, rows);
    }

}
