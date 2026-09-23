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
                OR LOWER(c.Code) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(c.Phone) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(c.FirstName) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(c.LastName) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(c.NationalCode) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(c.EconomicCode) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(c.RegistrationNumber) LIKE '%' + LOWER(@Search) + '%'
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
            ORDER BY c.Name ASC, c.Code ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize };
        List<CustomerRow> rows = (await connection.QueryAsync<CustomerRow>(dataSql, parameters)).AsList();
        Guid[] ids = [.. rows.Select(x => x.Id)];

        Dictionary<Guid, List<Guid>> memberships = [];
        Dictionary<Guid, int> storeCounts = [];
        if (ids.Length > 0)
        {
            const string membershipSql =
                """
                SELECT CustomerId, CategoryId
                FROM [customers].CustomerCategoryMemberships
                WHERE CustomerId IN @Ids
                """;

            IEnumerable<MembershipRow> membershipRows =
                await connection.QueryAsync<MembershipRow>(membershipSql, new { Ids = ids });

            memberships = membershipRows
                .GroupBy(x => x.CustomerId)
                .ToDictionary(x => x.Key, x => x.Select(y => y.CategoryId).OrderBy(y => y).ToList());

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

        var items = rows.Select(x => new CustomerItemResponse(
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
            memberships.GetValueOrDefault(x.Id) ?? [],
            storeCounts.GetValueOrDefault(x.Id),
            x.IsActive,
            x.CreatedAt,
            Convert.ToBase64String(x.RowVersion))).ToList();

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

    private sealed record MembershipRow(Guid CustomerId, Guid CategoryId);

    private sealed record StoreCountRow(Guid CustomerId, int StoreCount);
}
