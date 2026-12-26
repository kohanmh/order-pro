using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetStoreAccessGrants;

namespace OrderPro.Modules.Customers.Infrastructure.Customers;

internal sealed class AccessQueryRepository(IDapperQueryExecutor<CustomersQueryModule> executor) : IAccessQueryRepository
{
    public Task<bool> IsMemberAsync(Guid userId, Guid customerId, CancellationToken cancellationToken) =>
        executor.ExecuteScalarAsync<bool>(QueryConsistency.Strong, "Customers.IsMember", """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1 FROM [customers].CustomerMemberships WHERE UserId = @UserId AND CustomerId = @CustomerId
            ) THEN 1 ELSE 0 END AS bit);
            """, new { UserId = userId, CustomerId = customerId }, cancellationToken);

    public Task<bool> CanAccessStoreOrderHistoryAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken)
    {
        const string sql =
            """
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

        return executor.ExecuteScalarAsync<bool>(QueryConsistency.Strong, "Customers.CanAccessStoreOrderHistory", sql, new { UserId = userId, CustomerId = customerId, StoreId = storeId }, cancellationToken);
    }

    public Task<CustomerAccessState?> GetCurrentCustomerAccessAsync(
        Guid? userId, Guid customerId, CancellationToken cancellationToken) =>
        executor.QuerySingleOrDefaultAsync<CustomerAccessState>(QueryConsistency.Strong, "Customers.GetCurrentCustomerAccess", """
            SELECT c.IsActive, c.IsDeleted,
                CAST(CASE WHEN EXISTS (SELECT 1 FROM [customers].CustomerMemberships AS m
                    WHERE m.UserId = @UserId AND m.CustomerId = c.Id) THEN 1 ELSE 0 END AS bit) AS IsMember,
                CAST(CASE WHEN EXISTS (SELECT 1 FROM [customers].StoreAccessGrants AS g
                    WHERE g.UserId = @UserId AND g.CustomerId = c.Id) THEN 1 ELSE 0 END AS bit) AS HasStoreGrants
            FROM [customers].Customers AS c WHERE c.Id = @CustomerId;
            """, new { UserId = userId, CustomerId = customerId }, cancellationToken);

    public Task<IReadOnlyList<StoreAccessState>> GetCurrentStoresAsync(
        Guid? userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
        executor.QueryAsync<StoreAccessState>(QueryConsistency.Strong, "Customers.GetCurrentStores", """
            SELECT s.Id, s.CustomerId, s.Name, s.Code, s.IsActive,
                CAST(CASE WHEN EXISTS (SELECT 1 FROM [customers].StoreAccessGrants AS g
                    WHERE g.UserId = @UserId AND g.CustomerId = @CustomerId AND g.StoreId = s.Id)
                    THEN 1 ELSE 0 END AS bit) AS IsAssigned
            FROM [customers].Stores AS s
            WHERE (@StoreId IS NOT NULL AND s.Id = @StoreId) OR (@StoreId IS NULL AND s.CustomerId = @CustomerId)
            ORDER BY s.Name;
            """, new { UserId = userId, CustomerId = customerId, StoreId = storeId }, cancellationToken);

    public Task<IReadOnlyList<StoreAccessGrantRow>> GetStoreAccessGrantsAsync(Guid userId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                m.Id AS MembershipId,
                c.Id AS CustomerId,
                c.Name AS CustomerName,
                g.Id AS GrantId,
                s.Id AS StoreId,
                s.Name AS StoreName
            FROM [customers].Customers AS c
            INNER JOIN (
                SELECT UserId, CustomerId
                FROM [customers].CustomerMemberships
                WHERE UserId = @UserId
                UNION
                SELECT UserId, CustomerId
                FROM [customers].StoreAccessGrants
                WHERE UserId = @UserId
            ) AS access ON access.CustomerId = c.Id
            LEFT JOIN [customers].CustomerMemberships AS m
                ON m.UserId = @UserId AND m.CustomerId = c.Id
            LEFT JOIN [customers].StoreAccessGrants AS g
                ON g.UserId = @UserId AND g.CustomerId = c.Id
            LEFT JOIN [customers].Stores AS s ON s.Id = g.StoreId
            WHERE c.IsDeleted = 0
            ORDER BY c.Name, c.Id, s.Name, g.Id;
            """;

        return executor.QueryAsync<StoreAccessGrantRow>(QueryConsistency.Strong, "Customers.GetStoreAccessGrants", sql, new { UserId = userId }, cancellationToken);
    }

    public Task<DiscountCustomerRow?> GetDiscountCustomerAsync(Guid customerId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Id, Name, IsActive, IsDeleted, Phone, [Address], [PostalCode], NationalCode, EconomicCode
            FROM [customers].Customers
            WHERE Id = @CustomerId;
            """;

        return executor.QuerySingleOrDefaultAsync<DiscountCustomerRow>(QueryConsistency.Strong, "Customers.GetDiscountCustomer", sql, new { CustomerId = customerId }, cancellationToken);
    }

    public Task<DiscountStoreRow?> GetDiscountStoreAsync(Guid storeId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Id, [CustomerId], [Name], [IsActive], [Phone], [Address]
            FROM [customers].Stores
            WHERE Id = @StoreId;
            """;

        return executor.QuerySingleOrDefaultAsync<DiscountStoreRow>(QueryConsistency.Strong, "Customers.GetDiscountStore", sql, new { StoreId = storeId }, cancellationToken);
    }

    public Task<IReadOnlyList<Guid>> GetDiscountCustomerCategoryIdsAsync(Guid customerId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT CategoryId
            FROM [customers].CustomerCategoryMemberships
            WHERE CustomerId = @CustomerId
            ORDER BY CategoryId;
            """;

        return executor.QueryAsync<Guid>(QueryConsistency.Strong, "Customers.GetDiscountCustomerCategoryIds", sql, new { CustomerId = customerId }, cancellationToken);
    }

    public Task<IReadOnlyList<Guid>> GetDiscountStoreCategoryIdsAsync(Guid storeId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT CategoryId
            FROM [customers].StoreCategoryMemberships
            WHERE StoreId = @StoreId
            ORDER BY CategoryId;
            """;

        return executor.QueryAsync<Guid>(QueryConsistency.Strong, "Customers.GetDiscountStoreCategoryIds", sql, new { StoreId = storeId }, cancellationToken);
    }

    public Task<IReadOnlyList<DiscountRestrictionRow>> GetDiscountStoreRestrictionsAsync(
        Guid storeId,
        Guid[] storeCategories,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Scope, ScopeId, Kind, MethodId
            FROM [customers].StoreMethodRestrictions
            WHERE (Scope = N'Store' AND ScopeId = @StoreId)
               OR (@HasCategories = 1 AND Scope = N'StoreCategory' AND ScopeId IN @StoreCategories);
            """;

        return executor.QueryAsync<DiscountRestrictionRow>(QueryConsistency.Strong, "Customers.GetDiscountStoreRestrictions", sql, new { StoreId = storeId, HasCategories = storeCategories.Length > 0 ? 1 : 0, StoreCategories = storeCategories.Length == 0 ? new[] { Guid.Empty } : storeCategories }, cancellationToken);
    }

    public Task<IReadOnlyList<OrderableBranchRow>> GetOrderableBranchLinksAsync(Guid storeId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT DISTINCT VendorBranchId, VendorId
            FROM [customers].StoreVendorBranches
            WHERE StoreId = @StoreId
            ORDER BY VendorBranchId;
            """;

        return executor.QueryAsync<OrderableBranchRow>(QueryConsistency.Strong, "Customers.GetOrderableBranchLinks", sql, new { StoreId = storeId }, cancellationToken);
    }

}
