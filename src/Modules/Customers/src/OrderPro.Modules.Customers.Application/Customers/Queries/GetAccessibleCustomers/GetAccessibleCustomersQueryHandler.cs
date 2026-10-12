using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;

internal sealed class GetAccessibleCustomersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAccessibleCustomersQuery, IReadOnlyList<AccessibleCustomerResponse>>
{
    public async Task<Result<IReadOnlyList<AccessibleCustomerResponse>>> Handle(
        GetAccessibleCustomersQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT
                c.Id,
                c.Name,
                c.Code,
                c.EconomicCode,
                c.Phone,
                c.Address
            FROM [customers].Customers AS c
            WHERE c.IsActive = 1
              AND c.IsDeleted = 0
              AND EXISTS (
                    SELECT 1
                    FROM [customers].CustomerMemberships AS m
                    WHERE m.CustomerId = c.Id AND m.UserId = @UserId)
            ORDER BY c.Name;
            """;

        List<AccessibleCustomerResponse> items =
            (await connection.QueryAsync<AccessibleCustomerResponse>(sql, new { request.UserId })).AsList();

        return items;
    }
}
