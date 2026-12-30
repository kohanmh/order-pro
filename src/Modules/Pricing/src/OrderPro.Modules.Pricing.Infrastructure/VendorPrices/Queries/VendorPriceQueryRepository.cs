using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrice;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPriceHistory;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorPrices;

internal sealed class VendorPriceQueryRepository(IDapperQueryExecutor<PricingQueryModule> executor) : IVendorPriceQueryRepository
{
    public async Task<VendorPriceDetailRow?> GetAdminVendorPriceAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                p.[Id] AS {nameof(VendorPriceDetailRow.Id)},
                p.[VendorProductId] AS {nameof(VendorPriceDetailRow.VendorProductId)},
                p.[CustomerId] AS {nameof(VendorPriceDetailRow.CustomerId)},
                p.[StoreId] AS {nameof(VendorPriceDetailRow.StoreId)},
                p.[MinimumQuantity] AS {nameof(VendorPriceDetailRow.MinimumQuantity)},
                p.[Price] AS {nameof(VendorPriceDetailRow.Price)},
                p.[UnitCost] AS {nameof(VendorPriceDetailRow.UnitCost)},
                p.[ValidFromUtc] AS {nameof(VendorPriceDetailRow.ValidFromUtc)},
                p.[ValidUntilUtc] AS {nameof(VendorPriceDetailRow.ValidUntilUtc)},
                p.[IsActive] AS {nameof(VendorPriceDetailRow.IsActive)},
                p.[CreatedAtUtc] AS {nameof(VendorPriceDetailRow.CreatedAtUtc)},
                p.[RowVersion] AS {nameof(VendorPriceDetailRow.RowVersion)},
                vp.[ProductId] AS {nameof(VendorPriceDetailRow.ProductId)},
                b.[Id] AS {nameof(VendorPriceDetailRow.VendorBranchId)},
                b.[Name] AS {nameof(VendorPriceDetailRow.VendorBranchName)},
                v.[Id] AS {nameof(VendorPriceDetailRow.VendorId)},
                v.[Name] AS {nameof(VendorPriceDetailRow.VendorName)}
            FROM [pricing].VendorPrices AS p
            INNER JOIN [pricing].VendorProducts AS vp ON vp.Id = p.VendorProductId
            LEFT JOIN [pricing].VendorBranches AS b ON b.Id = vp.VendorBranchId
            LEFT JOIN [pricing].Vendors AS v ON v.Id = b.VendorId
            WHERE p.Id = @Id;
            """;
        return await executor.QuerySingleOrDefaultAsync<VendorPriceDetailRow>(QueryConsistency.Eventual, "pricing.GetAdminVendorPrice", sql, new { Id = id }, cancellationToken);
    }
    public async Task<bool> VendorPriceExistsAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CASE
                WHEN EXISTS (SELECT 1 FROM [pricing].VendorPrices WHERE Id = @Id)
                THEN CAST(1 AS bit)
                ELSE CAST(0 AS bit)
            END;
            """;
        return await executor.ExecuteScalarAsync<bool>(QueryConsistency.Eventual, "pricing.VendorPriceExists", sql, new { Id = id }, cancellationToken);
    }

    public async Task<IReadOnlyList<VendorPriceHistoryResponse>> GetAdminVendorPriceHistoryAsync(Guid vendorPriceId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                Id,
                VendorPriceId,
                VendorProductId,
                CustomerId,
                StoreId,
                MinimumQuantity,
                Price,
                UnitCost,
                ValidFromUtc,
                ValidUntilUtc,
                IsActive,
                ChangeKind,
                ChangedByUserId,
                ChangedAtUtc,
                CASE
                    WHEN StoreId IS NOT NULL THEN 'store'
                    WHEN CustomerId IS NOT NULL THEN 'customer'
                    ELSE 'global'
                END AS ScopeKind
            FROM [pricing].VendorPriceHistories
            WHERE VendorPriceId = @VendorPriceId
            ORDER BY ChangedAtUtc DESC, Id DESC;
            """;
        return await executor.QueryAsync<VendorPriceHistoryResponse>(QueryConsistency.Eventual, "pricing.GetAdminVendorPriceHistory", sql, new { VendorPriceId = vendorPriceId }, cancellationToken);
    }
    private const string FromAndWhere =
        """
        FROM [pricing].VendorPrices AS p
        INNER JOIN [pricing].VendorProducts AS vp ON vp.Id = p.VendorProductId
        LEFT JOIN [pricing].VendorBranches AS b ON b.Id = vp.VendorBranchId
        LEFT JOIN [pricing].Vendors AS v ON v.Id = b.VendorId
        WHERE
            (@VendorId IS NULL OR v.Id = @VendorId)
            AND (@BranchId IS NULL OR vp.VendorBranchId = @BranchId)
            AND (@VendorProductId IS NULL OR p.VendorProductId = @VendorProductId)
            AND (@CustomerId IS NULL OR p.CustomerId = @CustomerId)
            AND (@StoreId IS NULL OR p.StoreId = @StoreId)
            AND (@IsActive IS NULL OR p.IsActive = @IsActive)
            AND (@ValidFromUtc IS NULL OR p.ValidFromUtc >= @ValidFromUtc)
            AND (@ValidToUtc IS NULL OR p.ValidFromUtc <= @ValidToUtc OR (p.ValidUntilUtc IS NOT NULL AND p.ValidUntilUtc <= @ValidToUtc))
            AND (
                @Search IS NULL
                OR CONVERT(nvarchar(50), p.Price) LIKE '%' + @Search + '%'
                OR CONVERT(nvarchar(36), p.VendorProductId) LIKE '%' + @Search + '%'
                OR CONVERT(nvarchar(36), vp.ProductId) LIKE '%' + @Search + '%'
                OR LOWER(v.Name) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(b.Name, '')) LIKE '%' + LOWER(@Search) + '%'
                OR (@HasProductMatch = 1 AND vp.ProductId IN @ProductIds)
                OR (@HasCustomerMatch = 1 AND p.CustomerId IN @CustomerIds)
                OR (@HasStoreMatch = 1 AND p.StoreId IN @StoreIds)
            )
        """;

    public async Task<(int TotalCount, IReadOnlyList<PriceRow> Rows)> GetAdminVendorPricesAsync(GetAdminVendorPricesQuery request, string? search, Guid[] matchedProductIds, Guid[] matchedCustomerIds, Guid[] matchedStoreIds, int page, int pageSize, CancellationToken cancellationToken)
    {
        bool hasProductMatch = matchedProductIds.Length > 0;
        bool hasCustomerMatch = matchedCustomerIds.Length > 0;
        bool hasStoreMatch = matchedStoreIds.Length > 0;

        var parameters = new
        {
            Search = search,
            HasProductMatch = hasProductMatch ? 1 : 0,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            HasStoreMatch = hasStoreMatch ? 1 : 0,
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty],
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            StoreIds = hasStoreMatch ? matchedStoreIds : [Guid.Empty],
            VendorId = EmptyToNull(request.VendorId),
            BranchId = EmptyToNull(request.BranchId),
            VendorProductId = EmptyToNull(request.VendorProductId),
            CustomerId = EmptyToNull(request.CustomerId),
            StoreId = EmptyToNull(request.StoreId),
            request.IsActive,
            request.ValidFromUtc,
            request.ValidToUtc,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        string dataSql =
            $"""
            SELECT
                p.[Id] AS {nameof(PriceRow.Id)},
                p.[VendorProductId] AS {nameof(PriceRow.VendorProductId)},
                p.[CustomerId] AS {nameof(PriceRow.CustomerId)},
                p.[StoreId] AS {nameof(PriceRow.StoreId)},
                p.[MinimumQuantity] AS {nameof(PriceRow.MinimumQuantity)},
                p.[Price] AS {nameof(PriceRow.Price)},
                p.[UnitCost] AS {nameof(PriceRow.UnitCost)},
                p.[ValidFromUtc] AS {nameof(PriceRow.ValidFromUtc)},
                p.[ValidUntilUtc] AS {nameof(PriceRow.ValidUntilUtc)},
                p.[IsActive] AS {nameof(PriceRow.IsActive)},
                p.[CreatedAtUtc] AS {nameof(PriceRow.CreatedAtUtc)},
                p.[RowVersion] AS {nameof(PriceRow.RowVersion)},
                vp.[ProductId] AS {nameof(PriceRow.ProductId)},
                b.[Id] AS {nameof(PriceRow.VendorBranchId)},
                b.[Name] AS {nameof(PriceRow.VendorBranchName)},
                v.[Id] AS {nameof(PriceRow.VendorId)},
                v.[Name] AS {nameof(PriceRow.VendorName)}
            {FromAndWhere}
            ORDER BY p.ValidFromUtc DESC, p.MinimumQuantity DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        return await executor.QueryPageAsync<PriceRow>(QueryConsistency.Eventual, "pricing.GetAdminVendorPrices", $"SELECT COUNT(*) {FromAndWhere};{dataSql}", parameters, cancellationToken);
    }

    private static Guid? EmptyToNull(Guid? value) => value is Guid id && id != Guid.Empty ? id : null;
}