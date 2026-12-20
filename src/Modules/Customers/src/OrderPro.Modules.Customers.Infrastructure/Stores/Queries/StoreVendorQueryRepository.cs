using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.Application.Stores.Queries.Vendors;
using OrderPro.Modules.Customers.Application.Stores.Queries;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetAdminStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetAssignedVendorIdsForStore;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranchIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendors;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorsWithActivation;
using OrderPro.Modules.Customers.Application.Stores.Queries.IsVendorAssignedToStore;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Infrastructure.Stores;

internal sealed class StoreVendorQueryRepository(IDapperQueryExecutor<CustomersQueryModule> executor) : IStoreVendorQueryRepository
{
    public Task<IReadOnlyList<Guid>> GetAssignedVendorIdsForStoreAsync(Guid storeId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT DISTINCT [VendorId]
            FROM [customers].[StoreVendorBranches]
            WHERE [StoreId] = @StoreId AND [VendorId] <> '00000000-0000-0000-0000-000000000000';
            """;

        return executor.QueryAsync<Guid>("Customers.GetAssignedVendorIdsForStore", sql, new { StoreId = storeId }, cancellationToken);
    }

    public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(Guid storeId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT DISTINCT svb.[VendorBranchId]
            FROM [customers].[StoreVendorBranches] AS svb
            WHERE svb.[StoreId] = @StoreId
              AND svb.[VendorBranchId] <> @EmptyId;
            """;

        return executor.QueryAsync<Guid>("Customers.GetStoreVendorBranchIds", sql, new { StoreId = storeId, EmptyId = Guid.Empty }, cancellationToken);
    }

    public Task<bool> IsVendorAssignedToStoreAsync(Guid storeId, Guid vendorId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1
                FROM [customers].[StoreVendorBranches]
                WHERE [StoreId] = @StoreId AND [VendorId] = @VendorId
            ) THEN 1 ELSE 0 END AS bit);
            """;

        return executor.ExecuteScalarAsync<bool>("Customers.IsVendorAssignedToStore", sql, new { StoreId = storeId, VendorId = vendorId }, cancellationToken);
    }

    public Task<bool> StoreExistsAsync(Guid storeId, CancellationToken cancellationToken)
    {
        const string sql =
            "SELECT CASE WHEN EXISTS (SELECT 1 FROM [customers].Stores WHERE Id = @StoreId) THEN 1 ELSE 0 END;";

        return executor.ExecuteScalarAsync<bool>("Customers.StoreExists", sql, new { StoreId = storeId }, cancellationToken);
    }

    public Task<IReadOnlyList<StoreVendorBranchSqlRow>> GetStoreVendorBranchesAsync(Guid storeId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Id, StoreId, VendorId, VendorBranchId
            FROM [customers].StoreVendorBranches
            WHERE StoreId = @StoreId
            ORDER BY VendorId;
            """;

        return executor.QueryAsync<StoreVendorBranchSqlRow>("Customers.GetStoreVendorBranches", sql, new { StoreId = storeId }, cancellationToken);
    }

    public Task<IReadOnlyList<Guid>> GetActiveStoreVendorIdsAsync(Guid storeId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT DISTINCT VendorId
            FROM [customers].StoreVendorBranches
            WHERE StoreId = @StoreId;
            """;

        return executor.QueryAsync<Guid>("Customers.GetActiveStoreVendorIds", sql, new { StoreId = storeId }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<StoreVendorListRow> Items)> GetStoreVendorPageAsync(Guid? storeId, Guid? vendorId, string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [customers].[StoreVendorBranches] AS svb
            INNER JOIN [customers].[Stores] AS s
                ON s.[Id] = svb.[StoreId]
            WHERE (@StoreId IS NULL OR svb.[StoreId] = @StoreId)
              AND (@VendorId IS NULL OR svb.[VendorId] = @VendorId)
              AND (
                    @Search IS NULL
                    OR @Search = N''
                    OR LOWER(s.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            """;

        const string dataSql =
            $"""
            SELECT
                svb.[Id]             AS Id,
                svb.[StoreId]        AS StoreId,
                s.[Name]             AS StoreName,
                svb.[VendorId]       AS VendorId,
                svb.[VendorBranchId] AS VendorBranchId
            {baseSql}
            ORDER BY svb.[Id] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new { StoreId = storeId, VendorId = vendorId, Search = search, Offset = (page - 1L) * pageSize, PageSize = pageSize };
        const string sql = $"SELECT COUNT(*) {baseSql};{dataSql}";
        return executor.QueryPageAsync<StoreVendorListRow>("Customers.GetStoreVendorPage", sql, parameters, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<StoreVendorBranchSqlRow> Items)> GetAdminStoreVendorBranchPageAsync(Guid? storeId, Guid? vendorId, string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [customers].StoreVendorBranches AS svb
            INNER JOIN [customers].Stores AS s ON s.Id = svb.StoreId
            INNER JOIN [customers].Customers AS c ON c.Id = s.CustomerId
            WHERE c.IsDeleted = 0
              AND (@StoreId IS NULL OR svb.StoreId = @StoreId)
              AND (@VendorId IS NULL OR svb.VendorId = @VendorId)
              AND (
                    @Search IS NULL OR @Search = N''
                    OR s.Name LIKE N'%' + @Search + N'%'
                    OR s.Code LIKE N'%' + @Search + N'%'
                    OR c.Name LIKE N'%' + @Search + N'%')
            """;

        const string dataSql =
            $"""
            SELECT
                svb.Id,
                svb.StoreId,
                s.Name AS StoreName,
                s.CustomerId,
                c.Name AS CustomerName,
                svb.VendorId,
                svb.VendorBranchId
            {baseSql}
            ORDER BY c.Name, s.Name, svb.Id
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new { StoreId = storeId, VendorId = vendorId, Search = search, Offset = (page - 1L) * pageSize, PageSize = pageSize };
        const string sql = $"SELECT COUNT(*) {baseSql};{dataSql}";
        return executor.QueryPageAsync<StoreVendorBranchSqlRow>("Customers.GetAdminStoreVendorBranchPage", sql, parameters, cancellationToken);
    }
}
