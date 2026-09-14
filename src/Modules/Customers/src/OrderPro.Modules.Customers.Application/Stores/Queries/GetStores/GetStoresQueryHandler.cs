using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;

internal sealed class GetStoresQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStoresQuery, PaginatedResult<StoreItemResponse>>
{
    public async Task<Result<PaginatedResult<StoreItemResponse>>> Handle(
        GetStoresQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize < 1 ? 10 : request.PageSize;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string baseSql =
            """
            FROM [customers].Stores AS s
            INNER JOIN [customers].Customers AS c ON s.CustomerId = c.Id
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR LOWER(s.Name) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(s.Code) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(s.Phone) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(c.Name) LIKE '%' + LOWER(@Search) + '%'
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";

        int totalCount = await connection.ExecuteScalarAsync<int>(
            countSql,
            new { Search = request.SearchTerm });

        string dataSql =
            $"""
            SELECT
                s.Id AS Id,
                s.CustomerId AS CustomerId,
                c.Name AS CustomerName,
                s.Name AS Name,
                s.Code AS Code,
                s.Phone AS Phone,
                s.IsActive AS IsActive
            {baseSql}
            ORDER BY s.Name ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            Search = request.SearchTerm,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<StoreItemResponse> items =
            (await connection.QueryAsync<StoreItemResponse>(dataSql, parameters)).AsList();

        return new PaginatedResult<StoreItemResponse>(items, page, pageSize, totalCount);
    }
}
