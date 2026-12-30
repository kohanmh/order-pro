using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerStores;

internal sealed class GetCustomerStoresQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCustomerStoresQuery, IReadOnlyList<CustomerStoreResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerStoreResponse>>> Handle(
        GetCustomerStoresQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string customerSql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1
                FROM [customers].Customers
                WHERE Id = @CustomerId) THEN 1 ELSE 0 END;
            """;

        bool exists = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(customerSql, new { request.CustomerId }, cancellationToken: cancellationToken));
        if (!exists)
        {
            return Result.Failure<IReadOnlyList<CustomerStoreResponse>>(CustomerErrors.NotFound(request.CustomerId));
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        const string sql =
            """
            SELECT
                s.Id,
                s.CustomerId,
                s.Name,
                s.Code,
                s.Phone,
                s.IsActive,
                (
                    SELECT COUNT(*)
                    FROM [customers].StoreVendorBranches AS svb
                    WHERE svb.StoreId = s.Id
                ) AS BranchCount
            FROM [customers].Stores AS s
            WHERE s.CustomerId = @CustomerId
              AND (
                    @Search IS NULL
                    OR LOWER(s.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(s.Code) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(s.Phone) LIKE N'%' + LOWER(@Search) + N'%'
                    OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                  )
            ORDER BY s.Name, s.Id;
            """;

        List<CustomerStoreResponse> stores =
            (await connection.QueryAsync<CustomerStoreResponse>(new CommandDefinition(
                sql,
                new { request.CustomerId, Search = search },
                cancellationToken: cancellationToken))).AsList();

        return stores;
    }
}
