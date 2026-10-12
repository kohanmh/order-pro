using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using System.Data.Common;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.List;

internal sealed class GetCustomerCategoriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCustomerCategoriesQuery, PaginatedResult<CustomerCategoryItemResponse>>
{
    public async Task<Result<PaginatedResult<CustomerCategoryItemResponse>>> Handle(
        GetCustomerCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize < 1 ? 10 : request.PageSize;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string baseSql =
            """
            FROM customers.CustomerCategories AS cc
            WHERE
                (@Search IS NULL OR @Search = '')
                OR LOWER(cc.Name) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(cc.Slug) LIKE '%' + LOWER(@Search) + '%'
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, new { Search = request.SearchTerm });

        string dataSql =
            $"""
             SELECT
                 cc.Id AS Id,
                 cc.Name AS Name,
                 cc.Slug AS Slug,
                 cc.Color AS Color,
                 cc.SortOrder AS SortOrder,
                 cc.IsActive AS IsActive,
                 cc.RowVersion AS RowVersionBytes
             {baseSql}
             ORDER BY cc.Name ASC
             OFFSET @Offset ROWS
             FETCH NEXT @PageSize ROWS ONLY;
             """;

        var parameters = new
        {
            Search = request.SearchTerm,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<CategoryRow> rows = (await connection.QueryAsync<CategoryRow>(dataSql, parameters)).AsList();
        List<CustomerCategoryItemResponse> items =
        [
            .. rows.Select(x => new CustomerCategoryItemResponse(
                x.Id,
                x.Name,
                x.Slug,
                x.Color,
                x.SortOrder,
                x.IsActive,
                Convert.ToBase64String(x.RowVersionBytes)))
        ];

        var pagedData = new PaginatedResult<CustomerCategoryItemResponse>(items, page, pageSize, totalCount);

        return pagedData;
    }

    private sealed record CategoryRow(
        Guid Id,
        string Name,
        string Slug,
        string Color,
        int SortOrder,
        bool IsActive,
        byte[] RowVersionBytes);
}