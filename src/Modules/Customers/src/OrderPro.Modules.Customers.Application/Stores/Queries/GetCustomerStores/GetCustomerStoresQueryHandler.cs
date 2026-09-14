using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetCustomerStores;

internal sealed class GetCustomerStoresQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCustomerStoresQuery, IReadOnlyList<StoreItemResponse>>
{
    public async Task<Result<IReadOnlyList<StoreItemResponse>>> Handle(
        GetCustomerStoresQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string existsSql = "SELECT CASE WHEN EXISTS (SELECT 1 FROM [customers].Customers WHERE Id = @CustomerId) THEN 1 ELSE 0 END;";
        bool exists = await connection.ExecuteScalarAsync<bool>(existsSql, new { request.CustomerId });
        if (!exists)
        {
            return Result.Failure<IReadOnlyList<StoreItemResponse>>(CustomerErrors.NotFound(request.CustomerId));
        }

        const string sql =
            """
            SELECT
                s.Id,
                s.CustomerId,
                c.Name AS CustomerName,
                s.Name,
                s.Code,
                s.Phone,
                s.IsActive
            FROM [customers].Stores AS s
            INNER JOIN [customers].Customers AS c ON s.CustomerId = c.Id
            WHERE s.CustomerId = @CustomerId
            ORDER BY s.Name;
            """;

        List<StoreItemResponse> items =
            (await connection.QueryAsync<StoreItemResponse>(sql, new { request.CustomerId })).AsList();

        return items;
    }
}
