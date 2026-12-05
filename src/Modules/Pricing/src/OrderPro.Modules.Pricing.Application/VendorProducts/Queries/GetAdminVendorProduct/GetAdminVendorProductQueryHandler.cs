using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProduct;

internal sealed class GetAdminVendorProductQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalogClient)
    : IQueryHandler<GetAdminVendorProductQuery, VendorProductAdminResponse?>
{
    public async Task<Result<VendorProductAdminResponse?>> Handle(
        GetAdminVendorProductQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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

        VendorProductRow? row =
            await connection.QuerySingleOrDefaultAsync<VendorProductRow>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<VendorProductAdminResponse?>(VendorProductErrors.NotFound(request.Id));
        }

        IReadOnlyList<ProductLookupDto> products =
            await catalogClient.GetProductsAsync([row.ProductId], cancellationToken: cancellationToken);

        string? productName = products.FirstOrDefault(p => p.Id == row.ProductId)?.Name;

        return row.ToDetailResponse(productName);
    }
}

internal sealed record VendorProductRow(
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
    public static VendorProductAdminResponse ToDetailResponse(this VendorProductRow row, string? productName) =>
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
