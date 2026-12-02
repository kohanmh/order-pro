using System.Data.Common;
using Dapper;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

/// <summary>
/// Membership / store ownership / grants check without discount categories,
/// delivery address, or payment-method restriction payloads.
/// </summary>
internal static class StoreOrderableAccess
{
    public static async Task<bool> CanOrderAsync(
        DbConnection connection,
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || customerId == Guid.Empty || storeId == Guid.Empty)
        {
            return false;
        }

        const string sql =
            """
            SELECT
                CAST(CASE WHEN c.Id IS NULL OR c.IsDeleted = 1 THEN 0 ELSE 1 END AS bit) AS CustomerFound,
                CAST(ISNULL(c.IsActive, 0) AS bit) AS CustomerActive,
                CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM [customers].CustomerMemberships
                    WHERE UserId = @UserId AND CustomerId = @CustomerId) THEN 1 ELSE 0 END AS bit) AS IsMember,
                CAST(CASE WHEN s.Id IS NULL THEN 0 ELSE 1 END AS bit) AS StoreFound,
                CAST(ISNULL(s.IsActive, 0) AS bit) AS StoreActive,
                CAST(CASE WHEN s.CustomerId = @CustomerId THEN 1 ELSE 0 END AS bit) AS StoreBelongs,
                CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM [customers].StoreAccessGrants
                    WHERE UserId = @UserId AND CustomerId = @CustomerId) THEN 1 ELSE 0 END AS bit) AS Restricted,
                CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM [customers].StoreAccessGrants
                    WHERE UserId = @UserId AND StoreId = @StoreId) THEN 1 ELSE 0 END AS bit) AS Assigned
            FROM (SELECT 1 AS _) AS anchor
            LEFT JOIN [customers].Customers AS c ON c.Id = @CustomerId
            LEFT JOIN [customers].Stores AS s ON s.Id = @StoreId;
            """;

        AccessRow? row = await connection.QuerySingleOrDefaultAsync<AccessRow>(
            new CommandDefinition(
                sql,
                new { UserId = userId, CustomerId = customerId, StoreId = storeId },
                cancellationToken: cancellationToken));

        if (row is null || !row.CustomerFound || !row.StoreFound)
        {
            return false;
        }

        return AssistantScopePolicy.CanAccess(
            authenticated: true,
            customerActive: row.CustomerActive,
            customerMember: row.IsMember || delegated,
            storeActive: row.StoreActive,
            storeBelongsToCustomer: row.StoreBelongs,
            hasAuthoritativeStoreAssignments: row.Restricted,
            storeAssigned: row.Assigned);
    }

    private sealed record AccessRow(
        bool CustomerFound,
        bool CustomerActive,
        bool IsMember,
        bool StoreFound,
        bool StoreActive,
        bool StoreBelongs,
        bool Restricted,
        bool Assigned);
}
