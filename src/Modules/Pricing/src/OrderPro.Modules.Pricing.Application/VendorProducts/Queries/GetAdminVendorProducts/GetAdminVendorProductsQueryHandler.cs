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
                    @Search IS NULL
                    OR @Search = ''
                    OR p.VendorSku LIKE '%' + @Search + '%'
                    OR CONVERT(nvarchar(36), p.ProductId) LIKE '%' + @Search + '%'
                )
            """;

        var parameters = new
        {
            Search = term,
            VendorId = vendorId,
            BranchId = branchId,
            request.IsActive
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {baseSql};", parameters, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                p.[Id], 
                p.[VendorBranchId], 
                p.[ProductId], 
                p.[VendorSku], 
                p.[MinimumQuantity],
                p.[IsActive], p.[RowVersion],
                b.[Name] AS VendorBranchName,
                b.[VendorId] AS VendorId,
                v.[Name] AS VendorName
            {baseSql}
            ORDER BY p.[VendorBranchId], p.[VendorSku]
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<VendorProductListRow> rows = (await connection.QueryAsync<VendorProductListRow>(new CommandDefinition(
            dataSql,
            new
            {
                parameters.Search,
                parameters.VendorId,
                parameters.BranchId,
                parameters.IsActive,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            }, cancellationToken: cancellationToken))).AsList();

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
    public static VendorProductAdminItemResponse ToListItemResponse(
        this VendorProductListRow row,
        string? productName) =>
        new(
            row.Id,
            new VendorProductListNamedRef(row.VendorBranchId, row.VendorBranchName ?? string.Empty),
            new VendorProductListNamedRef(row.ProductId, productName ?? string.Empty),
            string.IsNullOrWhiteSpace(row.VendorSku) ? null : row.VendorSku,
            row.MinimumQuantity,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion),
            row.VendorId is Guid vendorId && vendorId != Guid.Empty
                ? new VendorProductListNamedRef(vendorId, row.VendorName ?? string.Empty)
                : null);
}
