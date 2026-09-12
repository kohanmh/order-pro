using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.List;

internal sealed class GetStoreCategoriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStoreCategoriesQuery, PaginatedResult<StoreCategoryItemResponse>>
{
    public async Task<Result<PaginatedResult<StoreCategoryItemResponse>>> Handle(
        GetStoreCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize < 1 ? 10 : request.PageSize;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string baseSql =
            """
            FROM customers.StoreCategories AS sc
            LEFT JOIN customers.StoreCategoryMemberships AS scm ON sc.Id = scm.CategoryId
            WHERE
                (@Search IS NULL OR @Search = '')
                OR LOWER(sc.Name) LIKE '%' + LOWER(@Search) + '%'
            """;

        string countSql = $"""SELECT COUNT(DISTINCT sc.Id) {baseSql};""";

        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, new { Search = request.SearchTerm });

        string dataSql =
            $"""
                SELECT
                    sc.Id AS Id,
                    sc.Name AS Name,
                    sc.DiscountPercent AS DiscountPercent,
                    0 AS StoreCounts,
                    sc.IsDefault AS IsDefault
                {baseSql}
                ORDER BY sc.SortOrder ASC, sc.Name ASC
                OFFSET @Offset ROWS
                FETCH NEXT @PageSize ROWS ONLY;
             """;

        var parameters = new { Search = request.SearchTerm, Offset = (page - 1) * pageSize, PageSize = pageSize };

        List<StoreCategoryItemResponse> items =
            (await connection.QueryAsync<StoreCategoryItemResponse>(dataSql, parameters))
            .AsList();

        var pagedData = new PaginatedResult<StoreCategoryItemResponse>(items, page, pageSize, totalCount);

        return pagedData;
    }
}