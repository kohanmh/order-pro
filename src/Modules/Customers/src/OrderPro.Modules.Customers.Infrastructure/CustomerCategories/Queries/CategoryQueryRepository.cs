using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.Get;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetAll;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetCustomerCategoriesByIds;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.List;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.Get;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetAll;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.List;
using OrderPro.Modules.Customers.Infrastructure.Database.Queries;

namespace OrderPro.Modules.Customers.Infrastructure.CustomerCategories;

internal sealed class CategoryQueryRepository(IDapperQueryExecutor<CustomersQueryModule> executor) : ICategoryQueryRepository
{
    public Task<CustomerCategoryDetailRow?> GetCustomerCategoryAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                Id,
                Name,
                Slug,
                Description,
                Color,
                SortOrder,
                IsActive,
                RowVersion
            FROM customers.CustomerCategories
            WHERE Id = @Id
            """;

        return executor.QuerySingleOrDefaultAsync<CustomerCategoryDetailRow>(QueryConsistency.Eventual, "Customers.GetCustomerCategory", sql, new { Id = id }, cancellationToken);
    }

    public Task<IReadOnlyList<CustomerCategoryLookupResponse>> GetAllCustomerCategoriesAsync(
        bool onlyActive,
        string? search,
        CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                Id AS  {nameof(CustomerCategoryLookupResponse.Id)},
                cc.Name AS {nameof(CustomerCategoryLookupResponse.Name)}
            FROM customers.CustomerCategories AS cc
            WHERE (@OnlyActive = 0 OR cc.IsActive = 1)
              AND (@Search IS NULL OR CONVERT(nvarchar(36), cc.Id) LIKE N'%' + @Search + N'%'
                   OR LOWER(cc.Name) LIKE N'%' + LOWER(@Search) + N'%')
            ORDER BY cc.Name ASC;
            """;

        return executor.QueryAsync<CustomerCategoryLookupResponse>(QueryConsistency.Eventual, "Customers.GetAllCustomerCategories", sql, new { OnlyActive = onlyActive ? 1 : 0, Search = search }, cancellationToken);
    }

    public Task<IReadOnlyList<CategoryNameResponse>> GetCustomerCategoriesByIdsAsync(
        IReadOnlyList<Guid> ids,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT cc.Id, cc.Name
            FROM [customers].CustomerCategories AS cc
            WHERE cc.Id IN @Ids;
            """;

        return executor.QueryAsync<CategoryNameResponse>(QueryConsistency.Eventual, "Customers.GetCustomerCategoriesByIds", sql, new { Ids = ids }, cancellationToken);
    }

    public Task<IReadOnlyList<CategoryNameResponse>> GetStoreCategoriesByIdsAsync(
        IReadOnlyList<Guid> ids,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT sc.Id, sc.Name
            FROM [customers].StoreCategories AS sc
            WHERE sc.Id IN @Ids;
            """;

        return executor.QueryAsync<CategoryNameResponse>(QueryConsistency.Eventual, "Customers.GetStoreCategoriesByIds", sql, new { Ids = ids }, cancellationToken);
    }

    public Task<IReadOnlyList<StoreCategorySearchRow>> SearchStoreCategoriesAsync(
        string? search,
        DateTime? createdAt,
        Guid? id,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                sc.[Id],
                sc.[Name],
                sc.[CreatedAt]
            FROM [customers].StoreCategories AS sc
            WHERE (@Search IS NULL OR LOWER(sc.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                   OR CONVERT(nvarchar(36), sc.[Id]) LIKE N'%' + @Search + N'%')
              AND (
                    @CreatedAt IS NULL
                    OR sc.[CreatedAt] < CONVERT(datetime2(7), @CreatedAt, 126)
                    OR (
                        sc.[CreatedAt] = CONVERT(datetime2(7), @CreatedAt, 126)
                        AND sc.[Id] < @Id
                    )
                  )
            ORDER BY
                sc.[CreatedAt] DESC,
                sc.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        var parameters = new { Search = search, CreatedAt = CustomerCursorTimestamp.ToParameter(createdAt), Id = id, Take = take };
        return executor.QueryAsync<StoreCategorySearchRow>(QueryConsistency.Eventual, "Customers.SearchStoreCategories", sql, parameters, cancellationToken);
    }

    public Task<StoreCategoryDetailRow?> GetStoreCategoryAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Id, Name, DiscountPercent, IsDefault, SortOrder
            FROM customers.StoreCategories
            WHERE Id = @Id
            """;

        return executor.QuerySingleOrDefaultAsync<StoreCategoryDetailRow>(QueryConsistency.Eventual, "Customers.GetStoreCategory", sql, new { Id = id }, cancellationToken);
    }

    public Task<IReadOnlyList<StoreCategoryRestrictionRow>> GetStoreCategoryRestrictionsAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Kind, MethodId
            FROM customers.StoreMethodRestrictions
            WHERE Scope = @Scope AND ScopeId = @Id
            """;

        return executor.QueryAsync<StoreCategoryRestrictionRow>(QueryConsistency.Eventual, "Customers.GetStoreCategoryRestrictions", sql, new { Scope = "StoreCategory", Id = id }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<CustomerCategoryListRow> Items)> GetCustomerCategoryPageAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM customers.CustomerCategories AS cc
            WHERE
                (@Search IS NULL OR @Search = '')
                OR LOWER(cc.Name) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(cc.Slug) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(cc.Color, '')) LIKE '%' + LOWER(@Search) + '%'
            """;

        const string dataSql =
            $"""
             SELECT
                cc.Id AS {nameof(CustomerCategoryListRow.Id)},
                cc.Name AS {nameof(CustomerCategoryListRow.Name)},
                cc.Slug AS {nameof(CustomerCategoryListRow.Slug)},
                cc.Color AS {nameof(CustomerCategoryListRow.Color)},
                cc.IsActive AS {nameof(CustomerCategoryListRow.IsActive)}

             {baseSql}
             ORDER BY cc.[Name] ASC
             OFFSET @Offset ROWS
             FETCH NEXT @PageSize ROWS ONLY;
             """;

        var parameters = new { Search = search, Offset = (page - 1L) * pageSize, PageSize = pageSize };
        const string sql = $"SELECT COUNT(*) {baseSql};{dataSql}";
        return executor.QueryPageAsync<CustomerCategoryListRow>(QueryConsistency.Eventual, "Customers.GetCustomerCategoryPage", sql, parameters, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<StoreCategoryItemResponse> Items)> GetStoreCategoryPageAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        const string whereClause =
            """
            WHERE (@Search IS NULL OR @Search = '' OR LOWER(sc.Name) LIKE '%' + LOWER(@Search) + '%'
                   OR CONVERT(nvarchar(32), sc.DiscountPercent) LIKE '%' + @Search + '%')
        """;

        const string dataSql =
            $"""
            SELECT
                sc.Id,
                sc.Name,
                sc.DiscountPercent,
                sc.IsDefault
                FROM customers.StoreCategories AS sc
            {whereClause}
            ORDER BY sc.Name ASC, sc.Id ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
        """;

        var parameters = new { Search = search, Offset = (page - 1L) * pageSize, PageSize = pageSize };
        const string sql = $"SELECT COUNT(sc.Id) FROM customers.StoreCategories AS sc {whereClause};{dataSql}";
        return executor.QueryPageAsync<StoreCategoryItemResponse>(QueryConsistency.Eventual, "Customers.GetStoreCategoryPage", sql, parameters, cancellationToken);
    }

    public Task<IReadOnlyList<Guid>> GetCustomerCampaignUsersAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT DISTINCT m.UserId
            FROM [customers].CustomerMemberships AS m
            INNER JOIN [customers].Customers AS c ON c.Id = m.CustomerId
            INNER JOIN [customers].CustomerCategoryMemberships AS cm
                ON cm.CustomerId = m.CustomerId
            INNER JOIN [customers].CustomerCategories AS cc
                ON cc.Id = cm.CategoryId
            WHERE cm.CategoryId IN @Ids
              AND c.IsDeleted = 0
              AND c.IsActive = 1
              AND cc.IsActive = 1
            """;

        return executor.QueryAsync<Guid>(QueryConsistency.Strong, "Customers.GetCustomerCampaignUsers", sql, new { Ids = ids }, cancellationToken);
    }

    public Task<IReadOnlyList<Guid>> GetStoreCampaignUsersAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT DISTINCT g.UserId
            FROM [customers].StoreAccessGrants AS g
            INNER JOIN [customers].Customers AS c ON c.Id = g.CustomerId
            INNER JOIN [customers].Stores AS s ON s.Id = g.StoreId
            INNER JOIN [customers].StoreCategoryMemberships AS scm
                ON scm.StoreId = g.StoreId
            INNER JOIN [customers].StoreCategories AS sc
                ON sc.Id = scm.CategoryId
            WHERE scm.CategoryId IN @Ids
              AND c.IsDeleted = 0
              AND c.IsActive = 1
              AND s.IsActive = 1
            """;

        return executor.QueryAsync<Guid>(QueryConsistency.Strong, "Customers.GetStoreCampaignUsers", sql, new { Ids = ids }, cancellationToken);
    }

    public Task<IReadOnlyList<Guid>> GetActiveCustomerCampaignCategoryIdsAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string sql =
            "SELECT Id FROM [customers].CustomerCategories WHERE IsActive = 1 AND Id IN @Ids;";

        return executor.QueryAsync<Guid>(QueryConsistency.Strong, "Customers.GetActiveCustomerCampaignCategoryIds", sql, new { Ids = ids }, cancellationToken);
    }

    public Task<IReadOnlyList<Guid>> GetExistingStoreCampaignCategoryIdsAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string sql =
            "SELECT Id FROM [customers].StoreCategories WHERE Id IN @Ids;";

        return executor.QueryAsync<Guid>(QueryConsistency.Strong, "Customers.GetExistingStoreCampaignCategoryIds", sql, new { Ids = ids }, cancellationToken);
    }
}
