using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.IsActiveStoreForCustomer;

internal sealed class IsActiveStoreForCustomerQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<IsActiveStoreForCustomerQuery, bool>
{
    public async Task<Result<bool>> Handle(
        IsActiveStoreForCustomerQuery request,
        CancellationToken cancellationToken)
    {
        if (request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return false;
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1
                FROM [customers].Stores
                WHERE Id = @StoreId
                  AND CustomerId = @CustomerId
                  AND IsActive = 1
            ) THEN 1 ELSE 0 END;
            """;

        return await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(
                sql,
                new { request.CustomerId, request.StoreId },
                cancellationToken: cancellationToken));
    }
}
