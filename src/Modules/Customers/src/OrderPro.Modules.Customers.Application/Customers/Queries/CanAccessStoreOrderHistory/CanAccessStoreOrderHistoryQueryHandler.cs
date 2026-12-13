using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessStoreOrderHistory;

internal sealed class CanAccessStoreOrderHistoryQueryHandler(IDbConnectionFactory connections)
    : IQueryHandler<CanAccessStoreOrderHistoryQuery, bool>
{
    public async Task<Result<bool>> Handle(CanAccessStoreOrderHistoryQuery request, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1
                FROM [customers].Stores AS s
                JOIN [customers].Customers AS c ON c.Id = s.CustomerId
                JOIN [customers].CustomerMemberships AS m ON m.CustomerId = c.Id AND m.UserId = @UserId
                WHERE s.Id = @StoreId AND s.CustomerId = @CustomerId AND c.IsActive = 1 AND c.IsDeleted = 0
                  AND (
                    NOT EXISTS (SELECT 1 FROM [customers].StoreAccessGrants AS g
                                WHERE g.CustomerId = c.Id AND g.UserId = @UserId)
                    OR EXISTS (SELECT 1 FROM [customers].StoreAccessGrants AS g
                               WHERE g.CustomerId = c.Id AND g.UserId = @UserId AND g.StoreId = s.Id)
                  )
            ) THEN 1 ELSE 0 END AS bit);
            """;
        await using DbConnection connection = await connections.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(sql, request, cancellationToken: cancellationToken));
    }
}
