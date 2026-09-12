using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;

internal sealed class GetCustomersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCustomersQuery, PaginatedResult<CustomerItemResponse>>
{
    public async Task<Result<PaginatedResult<CustomerItemResponse>>> Handle(GetCustomersQuery request, CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize < 1 ? 10 : request.PageSize;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
                """
        FROM [customers].Customers AS c
        WHERE
            @Search IS NULL
            OR @Search = ''
            OR LOWER(c.Name) LIKE '%' + LOWER(@Search) + '%'
        """;
        string countSql = $"SELECT COUNT(*) {baseSql};";

        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, new { Search = request.SearchTerm });

        string dataSql =
            $"""
                SELECT
                    c.Id AS Id,
                    c.Name AS Name,
                    c.FirstName,
                    c.LastName,
                    c.NationalCode,
                    c.EconomicCode,
                    c.CreditLimit,
                    c.CurrentCredit,
                    c.IsActive
                {baseSql}
                ORDER BY c.Name ASC
                OFFSET @Offset ROWS
                FETCH NEXT @PageSize ROWS ONLY;
             """;

        var parameters = new { Search = request.SearchTerm, Offset = (page - 1) * pageSize, PageSize = pageSize };

        List<CustomerItemResponse> items =
            (await connection.QueryAsync<CustomerItemResponse>(dataSql, parameters)).AsList();

        var pagedData = new PaginatedResult<CustomerItemResponse>(items, page, pageSize, totalCount);

        return pagedData;
    }
}