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
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string whereClause =
        """
            WHERE (
                @Search IS NULL
                OR @Search = ''
                OR LOWER(sc.Name) LIKE '%' + LOWER(@Search) + '%'
                OR CONVERT(nvarchar(32), sc.DiscountPercent) LIKE '%' + @Search + '%'
            )
        """;
        string countSql =
        $"""
        SELECT COUNT(sc.Id)
        FROM customers.StoreCategories AS sc
        {whereClause};
        """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
        countSql,
        new { Search = term }, cancellationToken: cancellationToken));


        string dataSql =
        $"""
            SELECT
                sc.Id,
                sc.Name,
                sc.DiscountPercent,
                sc.IsDefault
                FROM customers.StoreCategories AS sc
            {whereClause}
            ORDER BY sc.Name ASC, sc.Id ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
        """;

        var parameters = new
        {
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<StoreCategoryItemResponse> items =
            (await connection.QueryAsync<StoreCategoryItemResponse>(new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken)))
            .AsList();

        var pagedData = new PaginatedResult<StoreCategoryItemResponse>(
            items, page, pageSize, totalCount);

        return pagedData;
    }
}
