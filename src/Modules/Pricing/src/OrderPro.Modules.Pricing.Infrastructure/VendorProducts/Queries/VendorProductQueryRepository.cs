using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetActiveVendorOwners;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProduct;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProducts;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries.SearchAdminVendorProducts;
using ProductSearchRow = OrderPro.Modules.Pricing.Application.VendorProducts.Queries.SearchAdminVendorProducts.SearchAdminVendorProductsQueryHandler.VendorProductRow;

using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorProducts;

internal sealed class VendorProductQueryRepository(IDapperQueryExecutor<PricingQueryModule> executor) : IVendorProductQueryRepository
{
    public async Task<IReadOnlyList<ActiveVendorOwnerResponse>> GetActiveVendorOwnersAsync(Guid[] productIds, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT DISTINCT vp.ProductId, vb.VendorId
            FROM [pricing].VendorProducts AS vp
            INNER JOIN [pricing].VendorBranches AS vb ON vb.Id = vp.VendorBranchId
            WHERE vp.ProductId IN @ProductIds AND vp.IsActive = 1;
            """;
        return await executor.QueryAsync<ActiveVendorOwnerResponse>(QueryConsistency.Strong, "pricing.GetActiveVendorOwners", sql, new { ProductIds = productIds }, cancellationToken);
    }

    public async Task<VendorProductRow?> GetAdminVendorProductAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                p.[Id] AS {nameof(VendorProductRow.Id)},
                p.[VendorBranchId] AS {nameof(VendorProductRow.VendorBranchId)},
                p.[ProductId] AS {nameof(VendorProductRow.ProductId)},
                p.[VendorSku] AS {nameof(VendorProductRow.VendorSku)},
                p.[MinimumQuantity] AS {nameof(VendorProductRow.MinimumQuantity)},
                p.[IsActive] AS {nameof(VendorProductRow.IsActive)},
                p.[RowVersion] AS {nameof(VendorProductRow.RowVersion)},
                b.[Name] AS {nameof(VendorProductRow.VendorBranchName)},
                b.[VendorId] AS {nameof(VendorProductRow.VendorId)},
                v.[Name] AS {nameof(VendorProductRow.VendorName)}
            FROM [pricing].VendorProducts AS p
            LEFT JOIN [pricing].VendorBranches AS b ON b.Id = p.VendorBranchId
            LEFT JOIN [pricing].Vendors AS v ON v.Id = b.VendorId
            WHERE p.Id = @Id;
            """;
        return await executor.QuerySingleOrDefaultAsync<VendorProductRow>(QueryConsistency.Eventual, "pricing.GetAdminVendorProduct", sql, new { Id = id }, cancellationToken);
    }

    public async Task<(int TotalCount, List<VendorProductListRow> Rows)> GetAdminVendorProductsAsync(string term, Guid[] matchedProductIds, Guid? vendorId, Guid? branchId, bool? isActive, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [pricing].VendorProducts AS p
            LEFT JOIN [pricing].VendorBranches AS b ON b.Id = p.VendorBranchId
            LEFT JOIN [pricing].Vendors AS v ON v.Id = b.VendorId
            WHERE
                (@VendorId IS NULL OR b.VendorId = @VendorId)
                AND (@BranchId IS NULL OR p.VendorBranchId = @BranchId)
                AND (@IsActive IS NULL OR p.IsActive = @IsActive)
                AND (
                    @HasSearch = 0
                    OR p.VendorSku LIKE '%' + @Search + '%'
                    OR CONVERT(nvarchar(36), p.ProductId) LIKE '%' + @Search + '%'
                    OR LOWER(ISNULL(v.Name, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR LOWER(ISNULL(b.Name, '')) LIKE '%' + LOWER(@Search) + '%'
                    OR (@HasProductMatch = 1 AND p.ProductId IN @ProductIds)
                )
            """;

        string dataSql =
            $"""
            SELECT
                p.[Id] AS {nameof(VendorProductListRow.Id)},
                p.[VendorBranchId] AS {nameof(VendorProductListRow.VendorBranchId)},
                p.[ProductId] AS {nameof(VendorProductListRow.ProductId)},
                p.[VendorSku] AS {nameof(VendorProductListRow.VendorSku)},
                p.[MinimumQuantity] AS {nameof(VendorProductListRow.MinimumQuantity)},
                p.[IsActive] AS {nameof(VendorProductListRow.IsActive)},
                p.[RowVersion] AS {nameof(VendorProductListRow.RowVersion)},
                b.[Name] AS {nameof(VendorProductListRow.VendorBranchName)},
                b.[VendorId] AS {nameof(VendorProductListRow.VendorId)},
                v.[Name] AS {nameof(VendorProductListRow.VendorName)}
            {baseSql}
            ORDER BY p.[VendorBranchId], p.[VendorSku]
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        bool hasSearch = term.Length > 0;
        bool hasProductMatch = matchedProductIds.Length > 0;
        var parameters = new
        {
            Search = term, HasSearch = hasSearch ? 1 : 0, HasProductMatch = hasProductMatch ? 1 : 0,
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty], VendorId = vendorId, BranchId = branchId,
            IsActive = isActive, Offset = (page - 1) * pageSize, PageSize = pageSize
        };
        (int total, IReadOnlyList<VendorProductListRow> rows) = await executor.QueryPageAsync<VendorProductListRow>(
            QueryConsistency.Eventual, "pricing.GetAdminVendorProducts", $"SELECT COUNT(*) {baseSql};{dataSql}", parameters, cancellationToken);
        return (total, rows.ToList());
    }

    public async Task<List<ProductSearchRow>> SearchAdminVendorProductsAsync(string? search, Guid[] matchedProductIds, Guid? branchId, DateTime? createdAt, Guid? id, int take, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                p.[Id],
                p.[ProductId],
                p.[VendorSku],
                p.[CreatedAtUtc]
            FROM [pricing].VendorProducts AS p
            WHERE p.[IsActive] = 1
              AND (@VendorBranchId IS NULL OR p.[VendorBranchId] = @VendorBranchId)
              AND (
                    @HasSearch = 0
                    OR LOWER(p.[VendorSku]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR CONVERT(nvarchar(36), p.[ProductId]) LIKE N'%' + @Search + N'%'
                    OR (@HasProductMatch = 1 AND p.[ProductId] IN @ProductIds)
                  )
              AND (
                    @CreatedAt IS NULL
                    OR p.[CreatedAtUtc] < @CreatedAt
                    OR (
                        p.[CreatedAtUtc] = @CreatedAt
                        AND p.[Id] < @Id
                    )
                  )
            ORDER BY
                p.[CreatedAtUtc] DESC,
                p.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;
        bool hasProductMatch = matchedProductIds.Length > 0;
        return (await executor.QueryAsync<ProductSearchRow>(QueryConsistency.Eventual, "pricing.SearchAdminVendorProducts", sql,
            new { Search = search ?? string.Empty, HasSearch = search is not null ? 1 : 0, HasProductMatch = hasProductMatch ? 1 : 0,
                ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty], VendorBranchId = branchId, CreatedAt = createdAt, Id = id, Take = take }, cancellationToken)).ToList();
    }
}