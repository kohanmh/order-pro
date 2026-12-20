using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessStoreOrderHistory;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetStoreAccessGrants;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;

namespace OrderPro.Modules.Customers.Infrastructure.Customers;

internal sealed class AccessQueryRepository(IDapperQueryExecutor<CustomersQueryModule> executor) : IAccessQueryRepository
{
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

        return executor.ExecuteScalarAsync<bool>("Customers.CanAccessStoreOrderHistory", sql, new { UserId = userId, CustomerId = customerId, StoreId = storeId }, cancellationToken);
    }

    public Task<IReadOnlyList<AccessibleStoreResponse>> GetAccessibleStoresAsync(
        Guid userId,
        Guid? customerId,
        Guid? delegatedStoreId,
        CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                s.[Id] AS {nameof(AccessibleStoreResponse.Id)},
                s.[Name] AS {nameof(AccessibleStoreResponse.Name)},
                s.[Code] AS {nameof(AccessibleStoreResponse.Code)}
            FROM [customers].Stores AS s
            WHERE s.[CustomerId] = @CustomerId
              AND s.[IsActive] = 1
              AND (@DelegatedStoreId IS NULL OR s.[Id] = @DelegatedStoreId)
              AND (
                    NOT EXISTS (
                        SELECT 1 FROM [customers].StoreAccessGrants AS g
                        WHERE g.[UserId] = @UserId AND g.[CustomerId] = @CustomerId)
                    OR EXISTS (
                        SELECT 1 FROM [customers].StoreAccessGrants AS g
                        WHERE g.[UserId] = @UserId AND g.[StoreId] = s.[Id]))
            ORDER BY s.[Name];
            """;

        return executor.QueryAsync<AccessibleStoreResponse>("Customers.GetAccessibleStores", sql, new { UserId = userId, CustomerId = customerId, DelegatedStoreId = delegatedStoreId }, cancellationToken);
    }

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

        return executor.QueryAsync<StoreAccessGrantRow>("Customers.GetStoreAccessGrants", sql, new { UserId = userId }, cancellationToken);
    }

    public Task<DiscountCustomerRow?> GetDiscountCustomerAsync(Guid customerId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Id, Name, IsActive, IsDeleted, Phone, [Address], [PostalCode], NationalCode, EconomicCode
            FROM [customers].Customers
            WHERE Id = @CustomerId;
            """;

        return executor.QuerySingleOrDefaultAsync<DiscountCustomerRow>("Customers.GetDiscountCustomer", sql, new { CustomerId = customerId }, cancellationToken);
    }

    public Task<bool> HasDiscountCustomerMembershipAsync(Guid userId, Guid customerId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM [customers].CustomerMemberships
                WHERE UserId = @UserId AND CustomerId = @CustomerId) THEN 1 ELSE 0 END;
            """;

        return executor.ExecuteScalarAsync<bool>("Customers.HasDiscountCustomerMembership", sql, new { UserId = userId, CustomerId = customerId }, cancellationToken);
    }

    public Task<DiscountStoreRow?> GetDiscountStoreAsync(Guid storeId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Id, [CustomerId], [Name], [IsActive], [Phone], [Address]
            FROM [customers].Stores
            WHERE Id = @StoreId;
            """;

        return executor.QuerySingleOrDefaultAsync<DiscountStoreRow>("Customers.GetDiscountStore", sql, new { StoreId = storeId }, cancellationToken);
    }

    public Task<DiscountGrantRow> GetDiscountStoreGrantsAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM [customers].StoreAccessGrants
                    WHERE UserId = @UserId AND CustomerId = @CustomerId) THEN 1 ELSE 0 END AS bit) AS Restricted,
                CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM [customers].StoreAccessGrants
                    WHERE UserId = @UserId AND StoreId = @StoreId) THEN 1 ELSE 0 END AS bit) AS Assigned;
            """;

        return executor.QuerySingleAsync<DiscountGrantRow>("Customers.GetDiscountStoreGrants", sql, new { UserId = userId, CustomerId = customerId, StoreId = storeId }, cancellationToken);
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

        return executor.QueryAsync<Guid>("Customers.GetDiscountCustomerCategoryIds", sql, new { CustomerId = customerId }, cancellationToken);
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

        return executor.QueryAsync<Guid>("Customers.GetDiscountStoreCategoryIds", sql, new { StoreId = storeId }, cancellationToken);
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

        return executor.QueryAsync<DiscountRestrictionRow>("Customers.GetDiscountStoreRestrictions", sql, new { StoreId = storeId, HasCategories = storeCategories.Length > 0 ? 1 : 0, StoreCategories = storeCategories.Length == 0 ? new[] { Guid.Empty } : storeCategories }, cancellationToken);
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

        return executor.QueryAsync<OrderableBranchRow>("Customers.GetOrderableBranchLinks", sql, new { StoreId = storeId }, cancellationToken);
    }

    public Task<OrderableStoreAccessRow?> GetOrderableStoreAccessAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken)
    {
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

        return executor.QuerySingleOrDefaultAsync<OrderableStoreAccessRow>("Customers.GetOrderableStoreAccess", sql, new { UserId = userId, CustomerId = customerId, StoreId = storeId }, cancellationToken);
    }
}
