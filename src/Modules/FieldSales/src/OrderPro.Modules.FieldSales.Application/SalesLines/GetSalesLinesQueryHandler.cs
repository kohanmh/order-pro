using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;

namespace OrderPro.Modules.FieldSales.Application.SalesLines;

internal sealed class GetSalesLinesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetSalesLinesQuery, PaginatedResult<SalesLineResponse>>
{
    public async Task<Result<PaginatedResult<SalesLineResponse>>> Handle(
        GetSalesLinesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            filter,
            cancellationToken: cancellationToken));
        if (totalCount == 0)
        {
            return new PaginatedResult<SalesLineResponse>([], page, pageSize, 0);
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

        List<SalesLineMapper.SalesLineRow> rows =
            (await connection.QueryAsync<SalesLineMapper.SalesLineRow>(new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken))).AsList();
        return new PaginatedResult<SalesLineResponse>(
            rows.Select(row => SalesLineMapper.Map(row)).ToList(),
            page,
            pageSize,
            totalCount);
    }
}
