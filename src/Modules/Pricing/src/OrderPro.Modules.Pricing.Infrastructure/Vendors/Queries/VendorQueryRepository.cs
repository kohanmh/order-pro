using OrderPro.BuildingBlocks.Application.Data;
using ActiveVendorRow = OrderPro.Modules.Pricing.Application.Vendors.Queries.ListActiveVendors.ListActiveVendorsQueryHandler.VendorRow;
using AdminVendorListRow = OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendors.GetAdminVendorsQueryHandler.VendorListRow;
using AdminVendorRow = OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendor.GetAdminVendorQueryHandler.VendorDetailRow;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetActiveVendorIds;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetActiveVendorOffers;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendor;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendors;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorDirectory;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendors;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.ListActiveVendors;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendorProfiles;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendors;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.SearchVendors;
using VendorProfileRow = OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendorProfiles.LookupVendorProfilesQueryHandler.VendorRow;
using VendorSearchRow = OrderPro.Modules.Pricing.Application.Vendors.Queries.SearchVendors.SearchVendorsQueryHandler.VendorRow;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProducts;

using System.Text.Json;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Vendors.Queries;

namespace OrderPro.Modules.Pricing.Infrastructure.Vendors;

internal sealed class VendorQueryRepository(IDapperQueryExecutor<PricingQueryModule> executor) : IVendorQueryRepository
{
    public async Task<IReadOnlyList<Guid>> GetActiveVendorIdsAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT v.[Id]
            FROM [pricing].Vendors AS v
            INNER JOIN OPENJSON(@VendorIdsJson) WITH (Id uniqueidentifier '$') AS requested
                ON requested.Id = v.Id
            WHERE v.IsActive = 1;
            """;

        return await executor.QueryAsync<Guid>(QueryConsistency.Strong, "pricing.GetActiveVendorIds", sql, new { VendorIdsJson = JsonSerializer.Serialize(ids) }, cancellationToken);
    }

    public async Task<IReadOnlyList<ActiveBranchProductResponse>> GetActiveVendorOffersAsync(Guid vendorId, Guid[] productIds, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT v.[Id] AS {nameof(ActiveBranchProductResponse.VendorId)},
                   vp.[VendorBranchId] AS {nameof(ActiveBranchProductResponse.VendorBranchId)},
                   vp.[ProductId] AS {nameof(ActiveBranchProductResponse.ProductId)},
                   vp.[Id] AS {nameof(ActiveBranchProductResponse.VendorProductId)},
                   NULLIF(vp.[MinimumQuantity], 0) AS {nameof(ActiveBranchProductResponse.MinimumQuantity)}
            FROM [pricing].[VendorProducts] AS vp
            INNER JOIN [pricing].[VendorBranches] AS vb ON vb.[Id] = vp.[VendorBranchId]
            INNER JOIN [pricing].[Vendors] AS v ON v.[Id] = vb.[VendorId]
            WHERE v.[Id] = @VendorId
              AND vp.[ProductId] IN @ProductIds
              AND vp.[IsActive] = 1
              AND vb.[IsActive] = 1
              AND v.[IsActive] = 1;
            """;

        return await executor.QueryAsync<ActiveBranchProductResponse>(QueryConsistency.Strong, "pricing.GetActiveVendorOffers", sql, new { VendorId = vendorId, ProductIds = productIds }, cancellationToken);
    }

    public async Task<AdminVendorRow?> GetAdminVendorAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                v.[Id] AS {nameof(AdminVendorRow.Id)},
                v.[Name] AS {nameof(AdminVendorRow.Name)},
                v.[Code] AS {nameof(AdminVendorRow.Code)},
                v.[Phone] AS {nameof(AdminVendorRow.Phone)},
                v.[Address] AS {nameof(AdminVendorRow.Address)},
                v.[EconomicCode] AS {nameof(AdminVendorRow.EconomicCode)},
                v.[ImagePath] AS {nameof(AdminVendorRow.ImagePath)},
                v.[IsActive] AS {nameof(AdminVendorRow.IsActive)},
                v.[CreatedAtUtc] AS {nameof(AdminVendorRow.CreatedAtUtc)},
                v.[RowVersion] AS {nameof(AdminVendorRow.RowVersion)}
            FROM [pricing].Vendors AS v
            WHERE v.[Id] = @Id;
            """;

        return await executor.QuerySingleOrDefaultAsync<AdminVendorRow>(QueryConsistency.Eventual, "pricing.GetAdminVendor", sql, new { Id = id }, cancellationToken);
    }

    public async Task<(int TotalCount, IReadOnlyList<AdminVendorListRow> Rows)> GetAdminVendorsAsync(string term, bool? isActive, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [pricing].Vendors AS v
            WHERE
                (@IsActive IS NULL OR v.IsActive = @IsActive)
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR v.Name LIKE '%' + @Search + '%'
                    OR v.Code LIKE '%' + @Search + '%'
                    OR v.EconomicCode LIKE '%' + @Search + '%'
                    OR v.Phone LIKE '%' + @Search + '%'
                )
            """;

        string dataSql =
            $"""
            SELECT
                v.Id AS {nameof(AdminVendorListRow.Id)},
                v.Name AS {nameof(AdminVendorListRow.Name)},
                v.Code AS {nameof(AdminVendorListRow.Code)},
                v.Phone AS {nameof(AdminVendorListRow.Phone)},
                v.EconomicCode AS {nameof(AdminVendorListRow.EconomicCode)},
                v.ImagePath AS {nameof(AdminVendorListRow.ImagePath)},
                v.IsActive AS {nameof(AdminVendorListRow.IsActive)},
                v.RowVersion AS {nameof(AdminVendorListRow.RowVersion)}
            {baseSql}
            ORDER BY v.[Name] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        return await executor.QueryPageAsync<AdminVendorListRow>(QueryConsistency.Eventual, "pricing.GetAdminVendors", $"SELECT COUNT(*) {baseSql};{dataSql}", new { Search = term, IsActive = isActive, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }

    public async Task<IReadOnlyList<VendorDirectoryResponse>> GetVendorDirectoryAsync(CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                [Id]       AS {nameof(VendorDirectoryResponse.Id)},
                [Code]     AS {nameof(VendorDirectoryResponse.Code)},
                [Name]     AS {nameof(VendorDirectoryResponse.Name)},
                [IsActive] AS {nameof(VendorDirectoryResponse.IsActive)}
            FROM [pricing].[Vendors]
            ORDER BY [Name] ASC, [Id] ASC;
            """;

        return await executor.QueryAsync<VendorDirectoryResponse>(QueryConsistency.Eventual, "pricing.GetVendorDirectory", sql, null, cancellationToken);
    }

    public async Task<bool> IsActiveVendorAsync(Guid vendorId, CancellationToken cancellationToken)
    {
        const string vendorSql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM [pricing].Vendors WHERE Id = @VendorId AND IsActive = 1
            ) THEN 1 ELSE 0 END;
            """;
        return await executor.ExecuteScalarAsync<bool>(QueryConsistency.Strong, "pricing.IsActiveVendor", vendorSql, new { VendorId = vendorId }, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetVendorProductIdsAsync(Guid vendorId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT DISTINCT vp.ProductId
            FROM [pricing].VendorProducts AS vp
            INNER JOIN [pricing].VendorBranches AS vb ON vb.Id = vp.VendorBranchId
            WHERE vb.VendorId = @VendorId AND vb.IsActive = 1 AND vp.IsActive = 1
            ORDER BY vp.ProductId;
            """;
        return await executor.QueryAsync<Guid>(QueryConsistency.Strong, "pricing.GetVendorProductIds", sql, new { VendorId = vendorId }, cancellationToken);
    }

    public async Task<(int TotalCount, IReadOnlyList<VendorSummaryResponse> Items)> GetVendorsAsync(string term, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [pricing].Vendors AS v
            WHERE v.IsActive = 1
              AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR v.Name LIKE '%' + @Search + '%'
                    OR v.Code LIKE '%' + @Search + '%')
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";

        string dataSql =
            $"""
            SELECT
                v.Id AS {nameof(VendorSummaryResponse.Id)},
                v.Name AS {nameof(VendorSummaryResponse.Name)},
                v.ImagePath AS {nameof(VendorSummaryResponse.ImagePath)}
            {baseSql}
            ORDER BY v.Name ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        return await executor.QueryPageAsync<VendorSummaryResponse>(QueryConsistency.Eventual, "pricing.GetVendors", countSql + dataSql, new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }

    public async Task<IReadOnlyList<ActiveVendorRow>> ListActiveVendorsAsync(CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                v.[Id] AS {nameof(ActiveVendorRow.Id)},
                v.[Name] AS {nameof(ActiveVendorRow.Name)},
                v.[ImagePath] AS {nameof(ActiveVendorRow.ImagePath)}
            FROM [pricing].Vendors AS v
            WHERE v.[IsActive] = 1
            ORDER BY v.[Name] ASC, v.[Id] ASC;
            """;

        return await executor.QueryAsync<ActiveVendorRow>(QueryConsistency.Eventual, "pricing.ListActiveVendors", sql, null, cancellationToken);
    }

    public async Task<IReadOnlyList<VendorProfileRow>> LookupVendorProfilesAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                v.[Id] AS {nameof(VendorProfileRow.Id)},
                v.[Name] AS {nameof(VendorProfileRow.Name)},
                v.[ImagePath] AS {nameof(VendorProfileRow.ImagePath)}
            FROM [pricing].Vendors AS v
            WHERE v.[Id] IN @Ids;
            """;

        return await executor.QueryAsync<VendorProfileRow>(QueryConsistency.Eventual, "pricing.LookupVendorProfiles", sql, new { Ids = ids }, cancellationToken);
    }

    public async Task<IReadOnlyList<VendorLookupResponse>> LookupVendorsAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                v.[Id]    AS {nameof(VendorLookupResponse.VendorId)},
                v.[Name]  AS {nameof(VendorLookupResponse.VendorName)},
                vb.[Id]   AS {nameof(VendorLookupResponse.BranchId)},
                vb.[Name] AS {nameof(VendorLookupResponse.BranchName)}
            FROM [pricing].[Vendors] AS v
            INNER JOIN [pricing].[VendorBranches] AS vb
                ON vb.[VendorId] = v.[Id]
            WHERE v.[IsActive] = 1
              AND vb.[IsActive] = 1
              AND v.[Id] IN @Ids
            ORDER BY v.[Name] ASC, vb.[Name] ASC;
            """;

        return await executor.QueryAsync<VendorLookupResponse>(QueryConsistency.Strong, "pricing.LookupVendors", sql, new { Ids = ids }, cancellationToken);
    }

    public async Task<List<VendorSearchRow>> SearchVendorsAsync(string? search, DateTime? createdAt, Guid? id, int take, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                v.[Id],
                v.[Name],
                v.[ImagePath],
                v.[CreatedAtUtc]
            FROM [pricing].Vendors AS v
            WHERE v.[IsActive] = 1
              AND (
                    @Search IS NULL
                    OR LOWER(v.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(v.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(ISNULL(v.[EconomicCode], N'')) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CreatedAt IS NULL
                    OR v.[CreatedAtUtc] < @CreatedAt
                    OR (
                        v.[CreatedAtUtc] = @CreatedAt
                        AND v.[Id] < @Id
                    )
                  )
            ORDER BY
                v.[CreatedAtUtc] DESC,
                v.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        return (await executor.QueryAsync<VendorSearchRow>(QueryConsistency.Eventual, "pricing.SearchVendors", sql, new { Search = search, CreatedAt = createdAt, Id = id, Take = take }, cancellationToken)).ToList();
    }
}