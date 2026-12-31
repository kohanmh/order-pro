using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;

using OrderPro.Modules.FieldSales.Application.SalesLines;
using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesLines.Queries;

internal sealed partial class SalesLineQueryRepository
{
    public async Task<(int TotalCount, List<SalesLineMapper.SalesLineRow> Rows)> GetSalesLinesAsync(int page, int pageSize, string? search, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [fieldsales].SalesLines AS l
            WHERE
                (
                    @Search IS NULL
                    OR LOWER(l.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(l.Code) LIKE N'%' + LOWER(@Search) + N'%'
                    OR CONVERT(nvarchar(36), l.Id) LIKE N'%' + @Search + N'%'
                )
            """;
        var filter = new { Search = search };
        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "fieldsales.GetSalesLines.ExecuteScalarAsync", $"SELECT COUNT(*) {baseSql};",
            filter,
            cancellationToken);
        if (totalCount == 0)
        {
            return (0, []);
        }

        string sql =
            $"""
            SELECT
                l.Id,
                l.Name,
                l.Code,
                l.VendorBranchId,
                l.OutSourceId,
                l.IsActive,
                l.CreatedAtUtc,
                l.UpdatedAtUtc,
                l.RowVersion
            {baseSql}
            ORDER BY l.Code, l.Id
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows =
            (await executor.QueryAsync<SalesLineMapper.SalesLineRow>(QueryConsistency.Eventual, "fieldsales.GetSalesLines.QueryAsync", sql,
                new
                {
                    Search = search,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                },
                cancellationToken)).ToList();
        return (totalCount, rows);
    }
}
