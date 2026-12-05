using OrderPro.Modules.Customers.Domain.Customers;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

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

        const string sql =
            """
            SELECT
                Id,
                CustomerId,
                Name,
                Code,
                Phone,
                IsActive
            FROM [customers].Stores
            WHERE CustomerId = @CustomerId
            ORDER BY Name, Id;
            """;

        List<CustomerStoreResponse> stores =
            (await connection.QueryAsync<CustomerStoreResponse>(new CommandDefinition(sql, new { request.CustomerId }, cancellationToken: cancellationToken))).AsList();

        return stores;
    }
}
