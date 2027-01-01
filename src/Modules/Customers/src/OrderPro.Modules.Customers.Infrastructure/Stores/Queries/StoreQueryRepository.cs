using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.Application.Stores.Queries;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetMyStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.FindNearbyActiveStoreIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetIntelligenceStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStore;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreCategories;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreOptions;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByCustomerIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;
using OrderPro.Modules.Customers.Infrastructure.Customers;
using OrderPro.Modules.Customers.Infrastructure.Database.Queries;

namespace OrderPro.Modules.Customers.Infrastructure.Stores;

internal sealed class StoreQueryRepository(IDapperQueryExecutor<CustomersQueryModule> executor) : IStoreQueryRepository
{
    public Task<IReadOnlyList<StoreOptionResponse>> GetStoreOptionsAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT s.Id, s.CustomerId, s.Name, s.Code, s.IsActive
            FROM [customers].Stores AS s
            WHERE s.IsActive = 1
            ORDER BY s.Name;
            """;

        return executor.QueryAsync<StoreOptionResponse>(QueryConsistency.Eventual, "Customers.GetStoreOptions", sql, null, cancellationToken);
    }

    public Task<IReadOnlyList<StoreNameByCustomerRow>> GetStoresByCustomerIdsAsync(
        IReadOnlyList<Guid> customerIds,
        CancellationToken cancellationToken,
        CustomerSearchScope? scope = null)
    {
        const string sql =
            $"""
            SELECT s.CustomerId, s.Id, s.Name
            FROM [customers].Stores AS s
            INNER JOIN [customers].Customers AS c ON c.Id = s.CustomerId
            WHERE s.CustomerId IN @CustomerIds AND {CustomerSearchAccessSql.StoreVisibility}
            ORDER BY s.Name, s.Id;
            """;

        var parameters = new { CustomerIds = customerIds, CanReadDirectory = scope?.CanReadDirectory ?? true,
            scope?.UserId, scope?.DelegatedCustomerId, scope?.DelegatedStoreId };
        return scope is null
            ? executor.QueryAsync<StoreNameByCustomerRow>(QueryConsistency.Eventual, "Customers.GetStoresByCustomerIds", sql, parameters, cancellationToken)
            : executor.QueryAsync<StoreNameByCustomerRow>(QueryConsistency.Strong, "Customers.GetStoresByCustomerIds", sql, parameters, cancellationToken);
    }

    public Task<IReadOnlyList<StoreNameResponse>> GetStoresByIdsAsync(
        IReadOnlyList<Guid> ids, CancellationToken cancellationToken, CustomerSearchScope? scope = null)
    {
        const string sql =
            $"""
            SELECT s.Id, s.Name
            FROM [customers].Stores AS s
            INNER JOIN [customers].Customers AS c ON c.Id = s.CustomerId
            WHERE s.Id IN @Ids AND {CustomerSearchAccessSql.StoreVisibility};
            """;

        var parameters = new { Ids = ids, CanReadDirectory = scope?.CanReadDirectory ?? true,
            scope?.UserId, scope?.DelegatedCustomerId, scope?.DelegatedStoreId };
        return scope is null
            ? executor.QueryAsync<StoreNameResponse>(QueryConsistency.Eventual, "Customers.GetStoresByIds", sql, parameters, cancellationToken)
            : executor.QueryAsync<StoreNameResponse>(QueryConsistency.Strong, "Customers.GetStoresByIds", sql, parameters, cancellationToken);
    }

    public Task<IReadOnlyList<IntelligenceStoreResponse>> GetIntelligenceStoresAsync(Guid? customerId, string? search, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (2000)
                s.Id,
                s.CustomerId,
                s.Code,
                s.Name,
                s.CityId,
                s.IsActive
            FROM [customers].Stores AS s
            WHERE (@CustomerId IS NULL OR s.CustomerId = @CustomerId)
              AND (@Search IS NULL OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                   OR CONVERT(nvarchar(36), s.CustomerId) LIKE N'%' + @Search + N'%'
                   OR LOWER(s.Code) LIKE N'%' + LOWER(@Search) + N'%'
                   OR LOWER(s.Name) LIKE N'%' + LOWER(@Search) + N'%')
            ORDER BY s.Name;
            """;

        return executor.QueryAsync<IntelligenceStoreResponse>(QueryConsistency.Eventual, "Customers.GetIntelligenceStores", sql, new { CustomerId = customerId, Search = search }, cancellationToken);
    }

    public Task<IntelligenceStoreResponse?> GetIntelligenceStoreAsync(Guid storeId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT s.Id, s.CustomerId, s.Code, s.Name, s.CityId, s.IsActive
            FROM [customers].Stores AS s
            WHERE s.Id = @StoreId;
            """;

        return executor.QuerySingleOrDefaultAsync<IntelligenceStoreResponse>(QueryConsistency.Eventual, "Customers.GetIntelligenceStore", sql, new { StoreId = storeId }, cancellationToken);
    }

    public Task<IReadOnlyList<StoreSearchRow>> SearchStoresAsync(
        CustomerSearchScope scope,
        Guid? customerId,
        string? search,
        DateTime? createdAt,
        Guid? id,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                s.[Id],
                s.[Name],
                s.[CreatedAt]
            FROM [customers].Stores AS s
            INNER JOIN [customers].Customers AS c ON c.[Id] = s.[CustomerId]
            WHERE s.[IsActive] = 1
              AND c.[IsDeleted] = 0
              AND {CustomerSearchAccessSql.StoreVisibility}
              AND (@CustomerId IS NULL OR s.[CustomerId] = @CustomerId)
              AND (@Search IS NULL OR LOWER(s.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                   OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%')
              AND (
                    @CreatedAt IS NULL
                    OR s.[CreatedAt] < CONVERT(datetime2(7), @CreatedAt, 126)
                    OR (
                        s.[CreatedAt] = CONVERT(datetime2(7), @CreatedAt, 126)
                        AND s.[Id] < @Id
                    )
                  )
            ORDER BY
                s.[CreatedAt] DESC,
                s.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        var parameters = new
        {
            scope.UserId,
            scope.CanReadDirectory,
            scope.DelegatedCustomerId,
            scope.DelegatedStoreId,
            CustomerId = customerId,
            Search = search,
            CreatedAt = CustomerCursorTimestamp.ToParameter(createdAt),
            Id = id,
            Take = take
        };
        return executor.QueryAsync<StoreSearchRow>(QueryConsistency.Strong, "Customers.SearchStores", sql, parameters, cancellationToken);
    }

    public Task<bool> ExistsForCustomerLookupAsync(Guid customerId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1
                FROM [customers].Customers
                WHERE Id = @CustomerId) THEN 1 ELSE 0 END;
            """;

        return executor.ExecuteScalarAsync<bool>(QueryConsistency.Eventual, "Customers.ExistsForCustomerLookup", sql, new { CustomerId = customerId }, cancellationToken);
    }

    public Task<IReadOnlyList<CustomerStoreResponse>> GetCustomerStoresAsync(Guid customerId, string? search, CancellationToken cancellationToken)
    {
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

        return executor.QueryAsync<CustomerStoreResponse>(QueryConsistency.Eventual, "Customers.GetCustomerStores", sql, new { CustomerId = customerId , Search = search }, cancellationToken);
    }

    public Task<bool> StoreExistsForCategoriesAsync(Guid storeId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1 FROM [customers].Stores WHERE Id = @StoreId
            ) THEN 1 ELSE 0 END AS bit);
            """;

        return executor.ExecuteScalarAsync<bool>(QueryConsistency.Strong, "Customers.StoreExistsForCategories", sql, new { StoreId = storeId }, cancellationToken);
    }

    public Task<IReadOnlyList<StoreCategoryResponse>> GetAssignedStoreCategoriesAsync(Guid storeId, string? search, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                sc.[Id],
                sc.[Name]
            FROM [customers].StoreCategoryMemberships AS m
            INNER JOIN [customers].StoreCategories AS sc ON sc.Id = m.CategoryId
            WHERE m.StoreId = @StoreId
              AND (@Search IS NULL OR CONVERT(nvarchar(36), sc.[Id]) LIKE N'%' + @Search + N'%'
                   OR LOWER(sc.[Name]) LIKE N'%' + LOWER(@Search) + N'%')
            ORDER BY sc.[Name] ASC;
            """;

        return executor.QueryAsync<StoreCategoryResponse>(QueryConsistency.Strong, "Customers.GetAssignedStoreCategories", sql, new { StoreId = storeId , Search = search }, cancellationToken);
    }

    public Task<StoreOriginCoordinates?> GetStoreCoordinatesAsync(Guid originStoreId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (1) s.Latitude, s.Longitude
            FROM [customers].Stores AS s
            WHERE s.Id = @OriginStoreId
              AND s.IsActive = 1
              AND s.Latitude IS NOT NULL
              AND s.Longitude IS NOT NULL;
            """;

        return executor.QuerySingleOrDefaultAsync<StoreOriginCoordinates>(QueryConsistency.Strong, "Customers.GetStoreCoordinates", sql, new { OriginStoreId = originStoreId }, cancellationToken);
    }

    public Task<IReadOnlyList<NearbyStoreCandidate>> FindNearbyStoreCandidatesAsync(
        Guid originStoreId,
        int maxCandidates,
        double minLat,
        double maxLat,
        double minLon,
        double maxLon,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (@MaxCandidates)
                s.Id,
                s.Latitude,
                s.Longitude
            FROM [customers].Stores AS s
            WHERE s.IsActive = 1
              AND s.Id <> @OriginStoreId
              AND s.Latitude IS NOT NULL
              AND s.Longitude IS NOT NULL
              AND s.Latitude BETWEEN @MinLat AND @MaxLat
              AND s.Longitude BETWEEN @MinLon AND @MaxLon;
            """;

        return executor.QueryAsync<NearbyStoreCandidate>(QueryConsistency.Strong, "Customers.FindNearbyStoreCandidates", sql, new { OriginStoreId = originStoreId, MaxCandidates = maxCandidates, MinLat = minLat, MaxLat = maxLat, MinLon = minLon, MaxLon = maxLon }, cancellationToken);
    }

    public Task<IReadOnlyList<MyStoreRow>> GetMyStoresAsync(Guid userId, Guid customerId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT s.Id, s.Name, s.Address, s.PostalCode, s.IsActive, s.Latitude, s.Longitude, s.InitialCoverage
            FROM [customers].Stores AS s
            WHERE s.CustomerId = @CustomerId
              AND EXISTS (
                  SELECT 1
                  FROM [customers].CustomerMemberships AS m
                  INNER JOIN [customers].Customers AS c ON c.Id = m.CustomerId
                  WHERE m.CustomerId = s.CustomerId AND m.UserId = @UserId
                    AND c.IsActive = 1 AND c.IsDeleted = 0)
              AND (
                  NOT EXISTS (SELECT 1 FROM [customers].StoreAccessGrants AS g
                              WHERE g.CustomerId = s.CustomerId AND g.UserId = @UserId)
                  OR EXISTS (SELECT 1 FROM [customers].StoreAccessGrants AS g
                             WHERE g.CustomerId = s.CustomerId AND g.StoreId = s.Id AND g.UserId = @UserId))
            ORDER BY s.IsActive DESC, s.Name, s.Id;
            """;

        return executor.QueryAsync<MyStoreRow>(QueryConsistency.Strong, "Customers.GetMyStores", sql, new { UserId = userId, CustomerId = customerId }, cancellationToken);
    }

    public Task<IReadOnlyList<MyStoreBranchLinkRow>> GetMyStoreBranchLinksAsync(Guid customerId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT m.StoreId, m.VendorId, m.VendorBranchId
            FROM [customers].StoreVendorBranches AS m
            INNER JOIN [customers].Stores AS s ON s.Id = m.StoreId
            WHERE s.CustomerId = @CustomerId;
            """;

        return executor.QueryAsync<MyStoreBranchLinkRow>(QueryConsistency.Strong, "Customers.GetMyStoreBranchLinks", sql, new { CustomerId = customerId }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<StoreItemResponse> Items)> GetStorePageAsync(
        Guid? customerId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [customers].Stores AS s
            INNER JOIN [customers].Customers AS c ON s.CustomerId = c.Id
            WHERE c.IsDeleted = 0
                AND (@CustomerId IS NULL OR s.CustomerId = @CustomerId)
                AND (
                    @Search IS NULL
                    OR @Search = N''
                    OR s.Name  LIKE N'%' + @Search + N'%'
                    OR s.Code  LIKE N'%' + @Search + N'%'
                    OR s.Phone LIKE N'%' + @Search + N'%'
                    OR c.Name  LIKE N'%' + @Search + N'%'
                )
            """;

        const string dataSql =
            $"""
            SELECT
                s.Id AS Id,
                s.CustomerId AS CustomerId,
                c.Name AS CustomerName,
                s.Name AS Name,
                s.Code AS Code,
                s.Phone AS Phone,
                s.IsActive AS IsActive
            {baseSql}
            ORDER BY s.Name ASC, s.Id ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new { CustomerId = customerId, Search = search, Offset = (page - 1L) * pageSize, PageSize = pageSize };
        const string sql = $"SELECT COUNT(*) {baseSql};{dataSql}";
        return executor.QueryPageAsync<StoreItemResponse>(QueryConsistency.Eventual, "Customers.GetStorePage", sql, parameters, cancellationToken);
    }

    public Task<(StoreDetailRow? Store, IReadOnlyList<StoreAssignedCategoryResponse> Categories, IReadOnlyList<StoreMethodRestrictionRow> Restrictions)> GetStoreAsync(
        Guid storeId,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                s.Id,
                s.CustomerId,
                c.Name AS CustomerName,
                s.Name,
                s.Code,
                s.Phone,
                s.Fax,
                s.Address,
                s.PostalCode,
                s.Latitude,
                s.Longitude,
                s.TagCode,
                s.NfcTagGuid AS NfcTagUid,
                s.VisitQrCode,
                s.Description,
                s.DiscountPercent,
                s.IsActive,
                s.CreatedAt,
                s.RowVersion,
                city.Id AS CityId,
                city.Name AS CityName,
                s.InitialCoverage
            FROM [customers].Stores AS s
            LEFT JOIN [customers].Customers AS c ON s.CustomerId = c.Id
            LEFT JOIN [customers].Cities AS city ON s.CityId = city.Id
            WHERE s.Id = @StoreId;

            SELECT
                sc.Id,
                sc.Name
            FROM [customers].StoreCategoryMemberships AS scm
            INNER JOIN [customers].StoreCategories AS sc ON sc.Id = scm.CategoryId
            WHERE scm.StoreId = @StoreId
            ORDER BY sc.Name;

            SELECT
                r.Scope,
                r.ScopeId,
                r.Kind,
                r.MethodId
            FROM [customers].StoreMethodRestrictions AS r
            WHERE (r.Scope = N'Store' AND r.ScopeId = @StoreId)
               OR (r.Scope = N'StoreCategory' AND r.ScopeId IN (
                    SELECT scm.CategoryId
                    FROM [customers].StoreCategoryMemberships AS scm
                    WHERE scm.StoreId = @StoreId));
            """;

        return executor.QueryDetailAsync<StoreDetailRow, StoreAssignedCategoryResponse, StoreMethodRestrictionRow>(
            QueryConsistency.Eventual, "Customers.GetStore", sql, new { StoreId = storeId }, cancellationToken);
    }
    public Task<IReadOnlyList<Guid>> SearchStoreIdsAsync(string term, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (200) s.[Id]
            FROM [customers].Stores AS s
            WHERE
                LOWER(s.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(s.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(ISNULL(s.[Phone], N'')) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(36), s.[Id]) LIKE N'%' + @Search + N'%'
            ORDER BY s.[Name] ASC, s.[Id] ASC;
            """;
        return executor.QueryAsync<Guid>(QueryConsistency.Eventual, "Customers.SearchStoreIds", sql,
            new { Search = term }, cancellationToken);
    }
}
