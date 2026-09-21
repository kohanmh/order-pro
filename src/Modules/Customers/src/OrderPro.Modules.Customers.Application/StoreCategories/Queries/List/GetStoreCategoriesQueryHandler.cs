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
        const string whereClause =
        """
            WHERE (@Search IS NULL OR @Search = '' OR LOWER(sc.Name) LIKE '%' + LOWER(@Search) + '%')
        """;
        string countSql =
        $"""
        SELECT COUNT(sc.Id)
        FROM customers.StoreCategories AS sc
        {whereClause};
        """;

        int totalCount = await connection.ExecuteScalarAsync<int>(
        countSql,
        new { Search = request.SearchTerm });


        string dataSql =
        $"""
            SELECT
                sc.Id AS Id,
                sc.Name AS Name,
                sc.DiscountPercent AS DiscountPercent,
                COUNT(scm.StoreId) AS StoreCounts,
                sc.IsDefault AS IsDefault
            FROM customers.StoreCategories AS sc
            LEFT JOIN customers.StoreCategoryMemberships AS scm ON sc.Id = scm.CategoryId
            {whereClause}
            GROUP BY sc.Id, sc.Name, sc.DiscountPercent, sc.IsDefault, sc.SortOrder
            ORDER BY sc.SortOrder ASC, sc.Name ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
        """;

        var parameters = new
        {
            Search = request.SearchTerm,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<StoreCategoryItemResponse> items =
            (await connection.QueryAsync<StoreCategoryItemResponse>(dataSql, parameters))
            .AsList();

        var pagedData = new PaginatedResult<StoreCategoryItemResponse>(
            items, page, pageSize, totalCount);

        return pagedData;
    }
}