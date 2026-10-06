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
    public async Task<Result<PaginatedResult<CustomerItemResponse>>> Handle(
        GetCustomersQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 10,
            > 100 => 100,
            _ => request.PageSize
        };
        string term = (request.SearchTerm ?? string.Empty).Trim();
        if (term.Length > 100)
        {
            term = term[..100];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [customers].Customers AS c
            WHERE c.IsDeleted = 0
            AND (
                @Search IS NULL 
                OR @Search = '' 
                OR LOWER(c.Name) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(c.FirstName) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(c.LastName) LIKE '%' + LOWER(@Search) + '%'
                OR c.NationalCode = @Search
                OR c.EconomicCode = @Search
            )
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, new { Search = term });

        string dataSql =
            $"""
            SELECT
                c.Id,
                c.Code,
                c.Name,
                c.FirstName,
                c.LastName,
                c.NationalCode,
                c.EconomicCode,
                c.RegistrationNumber,
                c.Phone,
                c.Address,
                c.PostalCode,
                c.CreditLimit,
                c.CurrentCredit,
                c.IsActive,
                c.CreatedAt,
                c.RowVersion
            {baseSql}
            ORDER BY c.Name ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize };
        List<CustomerRow> rows = (await connection.QueryAsync<CustomerRow>(dataSql, parameters)).AsList();
        Guid[] ids = [.. rows.Select(x => x.Id)];

        Dictionary<Guid, List<CustomerListCategoryResponse>> categories = [];
        Dictionary<Guid, int> storeCounts = [];
        if (ids.Length > 0)
        {
            const string membershipSql =
                """
                SELECT
                    m.CustomerId,
                    cc.Id,
                    cc.Name,
                    cc.Color
                FROM [customers].CustomerCategoryMemberships AS m
                INNER JOIN [customers].CustomerCategories AS cc ON cc.Id = m.CategoryId
                WHERE m.CustomerId IN @Ids
                ORDER BY cc.Name, cc.Id
                """;

            IEnumerable<MembershipRow> membershipRows =
                await connection.QueryAsync<MembershipRow>(membershipSql, new { Ids = ids });

            categories = membershipRows
                .GroupBy(x => x.CustomerId)
                .ToDictionary(
                    x => x.Key,
                    x => x.Select(y => new CustomerListCategoryResponse(y.Id, y.Name, y.Color)).ToList());

            const string storeSql =
                """
                SELECT CustomerId, COUNT(*) AS StoreCount
                FROM [customers].Stores
                WHERE CustomerId IN @Ids
                GROUP BY CustomerId
                """;

            IEnumerable<StoreCountRow> storeRows =
                await connection.QueryAsync<StoreCountRow>(storeSql, new { Ids = ids });

            storeCounts = storeRows.ToDictionary(x => x.CustomerId, x => x.StoreCount);
        }

        var items = rows.Select(x =>
        {
            IReadOnlyList<CustomerListCategoryResponse> customerCategories =
                categories.GetValueOrDefault(x.Id) ?? [];

            return new CustomerItemResponse(
                x.Id,
                x.Code,
                x.Name,
                x.FirstName,
                x.LastName,
                x.NationalCode,
                x.EconomicCode,
                x.RegistrationNumber,
                x.Phone,
                x.Address,
                x.PostalCode,
                x.CreditLimit,
                x.CurrentCredit,
                x.CreditLimit - x.CurrentCredit,
                customerCategories.Select(c => c.Id).ToList(),
                customerCategories,
                storeCounts.GetValueOrDefault(x.Id),
                x.IsActive,
                x.CreatedAt,
                Convert.ToBase64String(x.RowVersion));
        }).ToList();

        return new PaginatedResult<CustomerItemResponse>(items, page, pageSize, totalCount);
    }

    private sealed record CustomerRow(
        Guid Id,
        string Code,
        string Name,
        string FirstName,
        string LastName,
        string NationalCode,
        string EconomicCode,
        string RegistrationNumber,
        string Phone,
        string Address,
        string PostalCode,
        decimal CreditLimit,
        decimal CurrentCredit,
        bool IsActive,
        DateTime CreatedAt,
        byte[] RowVersion);

    private sealed record MembershipRow(Guid CustomerId, Guid Id, string Name, string Color);

    private sealed record StoreCountRow(Guid CustomerId, int StoreCount);
}
