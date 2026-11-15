using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProducts;

internal sealed class GetAdminVendorProductsQueryHandler(IDbConnectionFactory dbConnectionFactory, ICatalogClient catalogClient)
    : IQueryHandler<GetAdminVendorProductsQuery, PaginatedResult<VendorProductAdminResponse>>
{
    public async Task<Result<PaginatedResult<VendorProductAdminResponse>>> Handle(
        GetAdminVendorProductsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        Guid? vendorId = request.VendorId is Guid id && id != Guid.Empty ? id : null;
        Guid? branchId = request.BranchId is Guid branch && branch != Guid.Empty ? branch : null;

        Guid[]? catalogProductIds = null;
        if (!string.IsNullOrWhiteSpace(term))
        {
            IReadOnlyList<ProductLookupDto> matched =
                await catalogClient.SearchProductsAsync(term, cancellationToken);
            catalogProductIds = [.. matched.Select(x => x.Id).Where(x => x != Guid.Empty).Distinct()];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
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
                    OR (
                        @HasCatalogMatches = 1
                        AND p.ProductId IN @CatalogProductIds
                    )
                )
            """;

        var parameters = new
        {
            Search = term,
            VendorId = vendorId,
            BranchId = branchId,
            request.IsActive,
            HasCatalogMatches = catalogProductIds is { Length: > 0 } ? 1 : 0,
            CatalogProductIds = catalogProductIds is { Length: > 0 } ? catalogProductIds : [Guid.Empty]
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {baseSql};",
            parameters);

        string dataSql =
            $"""
            SELECT
                p.Id, p.VendorBranchId, p.ProductId, p.VendorSku, p.MinimumQuantity,
                p.IsActive, p.CreatedAtUtc, p.UpdatedAtUtc, p.RowVersion,
                b.Name AS VendorBranchName,
                b.VendorId AS VendorId,
                v.Name AS VendorName
            {baseSql}
            ORDER BY p.VendorBranchId, p.VendorSku
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<VendorProductRow> rows = (await connection.QueryAsync<VendorProductRow>(
            dataSql,
            new
            {
                parameters.Search,
                parameters.VendorId,
                parameters.BranchId,
                parameters.IsActive,
                parameters.HasCatalogMatches,
                parameters.CatalogProductIds,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            })).AsList();

        if (rows.Count == 0)
        {
            return new PaginatedResult<VendorProductAdminResponse>([], page, pageSize, totalCount);
        }

        Guid[] productIds = [.. rows.Select(r => r.ProductId).Distinct()];
        IReadOnlyList<ProductLookupDto> products = await catalogClient.GetProductsAsync(productIds, cancellationToken: cancellationToken);
        var productNames = products.ToDictionary(p => p.Id, p => p.Name);

        var items = rows
           .Select(r => VendorProductAdminMapping.ToResponse(r, productNames.GetValueOrDefault(r.ProductId)))
           .ToList();

        return new PaginatedResult<VendorProductAdminResponse>(items, page, pageSize, totalCount);
    }
}

internal sealed record VendorProductRow(
    Guid Id,
    Guid VendorBranchId,
    Guid ProductId,
    string VendorSku,
    int? MinimumQuantity,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    byte[] RowVersion,
    string? VendorBranchName,
    Guid? VendorId,
    string? VendorName);

internal static class VendorProductAdminMapping
{
    public static VendorProductAdminResponse ToResponse(VendorProductRow row, string? productName) =>
        new(
            row.Id,
            new VendorProductNamedRef(row.VendorBranchId, row.VendorBranchName ?? string.Empty),
            new VendorProductNamedRef(row.ProductId, productName ?? string.Empty),
            string.IsNullOrWhiteSpace(row.VendorSku) ? null : row.VendorSku,
            row.MinimumQuantity,
            row.IsActive,
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            Convert.ToBase64String(row.RowVersion),
            row.VendorId is Guid vendorId && vendorId != Guid.Empty
                ? new VendorProductNamedRef(vendorId, row.VendorName ?? string.Empty)
                : null);
}
