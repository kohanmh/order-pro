using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.Domain.VendorProducts;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProduct;

internal sealed class GetAdminVendorProductQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalogClient)
    : IQueryHandler<GetAdminVendorProductQuery, VendorProductAdminResponse>
{
    public async Task<Result<VendorProductAdminResponse>> Handle(
        GetAdminVendorProductQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                p.[Id], p.[VendorBranchId], p.[ProductId], p.[VendorSku], p.[MinimumQuantity],
                p.[IsActive], p.[RowVersion],
                b.[Name] AS VendorBranchName,
                b.[VendorId] AS VendorId,
                v.[Name] AS VendorName
            FROM [pricing].VendorProducts AS p
            LEFT JOIN [pricing].VendorBranches AS b ON b.Id = p.VendorBranchId
            LEFT JOIN [pricing].Vendors AS v ON v.Id = b.VendorId
            WHERE p.Id = @Id;
            """;

        VendorProductDetailRow? row =
            await connection.QuerySingleOrDefaultAsync<VendorProductDetailRow>(sql, new { request.Id });
        if (row is null)
        {
            return Result.Failure<VendorProductAdminResponse>(VendorProductErrors.NotFound(request.Id));
        }

        IReadOnlyList<ProductLookupDto> products =
            await catalogClient.GetProductsAsync([row.ProductId], cancellationToken: cancellationToken);
        string? productName = products.FirstOrDefault(p => p.Id == row.ProductId)?.Name;

        return row.ToDetailResponse(productName);
    }
}

internal sealed record VendorProductDetailRow(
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

file static class VendorProductDetailRowMapping
{
    public static VendorProductAdminResponse ToDetailResponse(
        this VendorProductDetailRow row,
        string? productName) =>
        new(
            row.Id,
            new VendorProductDetailNamedRef(row.VendorBranchId, row.VendorBranchName ?? string.Empty),
            new VendorProductDetailNamedRef(row.ProductId, productName ?? string.Empty),
            string.IsNullOrWhiteSpace(row.VendorSku) ? null : row.VendorSku,
            row.MinimumQuantity,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion),
            row.VendorId is Guid vendorId && vendorId != Guid.Empty
                ? new VendorProductDetailNamedRef(vendorId, row.VendorName ?? string.Empty)
                : null);
}
