using OrderPro.Modules.Customers.Domain.Customers;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;

internal sealed class GetAccessibleStoresQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAccessibleStoresQuery, IReadOnlyList<AccessibleStoreResponse>>
{
    public async Task<Result<IReadOnlyList<AccessibleStoreResponse>>> Handle(
        GetAccessibleStoresQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string memberSql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM [customers].CustomerMemberships
                WHERE UserId = @UserId AND CustomerId = @CustomerId) THEN 1 ELSE 0 END;
            """;

        bool isMember = await connection.ExecuteScalarAsync<bool>(
            memberSql,
            new { request.UserId, request.CustomerId });

        if (!CustomerAccessPolicy.CanAccessCustomer(isMember) && !request.DelegatedStoreId.HasValue)
        {
            return Result.Failure<IReadOnlyList<AccessibleStoreResponse>>(CustomerErrors.NotFound(request.CustomerId));
        }

        const string sql =
            """
            SELECT
                s.Id,
                s.Name,
                s.Code
                --s.Phone,
                --s.Address,
                --s.PostalCode
            FROM [customers].Stores AS s
            WHERE s.CustomerId = @CustomerId
              AND s.IsActive = 1
              AND (@DelegatedStoreId IS NULL OR s.Id = @DelegatedStoreId)
              AND (
                    NOT EXISTS (
                        SELECT 1 FROM [customers].StoreAccessGrants AS g
                        WHERE g.UserId = @UserId AND g.CustomerId = @CustomerId)
                    OR EXISTS (
                        SELECT 1 FROM [customers].StoreAccessGrants AS g
                        WHERE g.UserId = @UserId AND g.StoreId = s.Id))
            ORDER BY s.Name;
            """;

        List<AccessibleStoreResponse> items =
            (await connection.QueryAsync<AccessibleStoreResponse>(sql, new
            {
                request.UserId,
                request.CustomerId,
                request.DelegatedStoreId
            })).AsList();

        return items;
    }
}
