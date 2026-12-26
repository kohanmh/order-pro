using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProducts;

internal sealed class GetAdminVendorProductsQueryHandler(IDbConnectionFactory dbConnectionFactory, ICatalogApi catalogApi)
    : IQueryHandler<GetAdminVendorProductsQuery, PaginatedResult<VendorProductAdminItemResponse>>
{
    public async Task<Result<PaginatedResult<VendorProductAdminItemResponse>>> Handle(
        GetAdminVendorProductsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        Guid? vendorId = request.VendorId is Guid id && id != Guid.Empty ? id : null;
        Guid? branchId = request.BranchId is Guid branch && branch != Guid.Empty ? branch : null;

        Guid[] matchedProductIds = [];
        if (term.Length > 0)
        {
            matchedProductIds =
            [
                .. (await catalogApi.SearchProductIdsAsync(term, includeInactive: true, cancellationToken))
                    .Where(productId => productId != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasSearch = term.Length > 0;
        bool hasProductMatch = matchedProductIds.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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

        var filterParameters = new
        {
            Search = term,
            HasSearch = hasSearch ? 1 : 0,
            HasProductMatch = hasProductMatch ? 1 : 0,
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty],
            VendorId = vendorId,
            BranchId = branchId,
            request.IsActive
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {baseSql};", filterParameters, cancellationToken: cancellationToken));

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

        var pagedParameters = new Parameters(
            filterParameters.Search,
            filterParameters.HasSearch,
            filterParameters.HasProductMatch,
            filterParameters.ProductIds,
            filterParameters.VendorId,
            filterParameters.BranchId,
            filterParameters.IsActive,
            Offset: (page - 1) * pageSize,
            PageSize: pageSize);

        List<VendorProductListRow> rows = (await connection.QueryAsync<VendorProductListRow>(new CommandDefinition(
            dataSql,
            pagedParameters,
            cancellationToken: cancellationToken))).AsList();

        if (rows.Count == 0)
        {
            return new PaginatedResult<VendorProductAdminItemResponse>([], page, pageSize, totalCount);
        }

        Guid[] productIds = [.. rows.Select(r => r.ProductId).Distinct()];
        IReadOnlyList<CatalogProductLookupItem> products =
            await catalogApi.LookupProductsAsync(productIds, cancellationToken);

        var productNames = products
            .Where(p => p.Id != Guid.Empty)
            .GroupBy(p => p.Id)
            .ToDictionary(g => g.Key, g => g.First().Name);

        var items = rows
            .Select(r => r.ToListItemResponse(productNames.GetValueOrDefault(r.ProductId)))
            .ToList();

        return new PaginatedResult<VendorProductAdminItemResponse>(items, page, pageSize, totalCount);
    }

    private sealed record Parameters(
        string Search,
        int HasSearch,
        int HasProductMatch,
        Guid[] ProductIds,
        Guid? VendorId,
        Guid? BranchId,
        bool? IsActive,
        int Offset,
        int PageSize);
}

internal sealed record VendorProductListRow(
    Guid Id,
    Guid VendorBranchId,
    Guid ProductId,
    string VendorSku,
    int? MinimumQuantity,
    bool IsActive,
    byte[] RowVersion,
    string? VendorBranchName,
    Guid? VendorId,
    string? VendorName);

file static class VendorProductListRowMapping
{
    public static VendorProductAdminItemResponse ToListItemResponse(this VendorProductListRow row, string? productName) =>
        new(
            row.Id,
            new NamedRef(row.VendorBranchId, row.VendorBranchName ?? string.Empty),
            new NamedRef(row.ProductId, productName ?? string.Empty),
            string.IsNullOrWhiteSpace(row.VendorSku) ? null : row.VendorSku,
            row.MinimumQuantity,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion),
            row.VendorId is Guid vendorId && vendorId != Guid.Empty ? new NamedRef(vendorId, row.VendorName ?? string.Empty) : null);
}