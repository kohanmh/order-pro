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
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string baseSql =
            """
            FROM customers.CustomerCategories AS cc
            WHERE
                (
                    @Search IS NULL
                    OR @Search = ''
                    OR LOWER(cc.Name) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(cc.Slug) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(ISNULL(cc.Color, '')) LIKE '%' + LOWER(@Search) + '%'
                )
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, new { Search = term }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
             SELECT
                cc.Id AS {nameof(CategoryRow.Id)},
                cc.Name AS {nameof(CategoryRow.Name)},
                cc.Slug AS {nameof(CategoryRow.Slug)},
                cc.Color AS {nameof(CategoryRow.Color)},
                cc.IsActive AS {nameof(CategoryRow.IsActive)}
             
             {baseSql}
             ORDER BY cc.[Name] ASC
             OFFSET @Offset ROWS
             FETCH NEXT @PageSize ROWS ONLY;
             """;

        var parameters = new
        {
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<CategoryRow> rows = (await connection.QueryAsync<CategoryRow>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();

        List<CustomerCategoryItemResponse> items =
        [
            .. rows.Select(x => new CustomerCategoryItemResponse(x.Id,x.Name,x.Slug,x.IsActive, x.Color))
        ];

        var pagedData = new PaginatedResult<CustomerCategoryItemResponse>(items, page, pageSize, totalCount);

        return pagedData;
    }

    private sealed record CategoryRow(
        Guid Id,
        string Name,
         string Slug,
        string Color,
         bool IsActive);
}
