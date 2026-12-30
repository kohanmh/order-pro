using OrderPro.Modules.Pricing.Application.VendorProducts.Queries;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Pricing.Domain.VendorProducts;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProduct;

internal sealed class GetAdminVendorProductQueryHandler(
    IVendorProductQueryRepository repository,
    ICatalogProductDirectoryApi catalogApi)
    : IQueryHandler<GetAdminVendorProductQuery, VendorProductAdminResponse?>
{
    public async Task<Result<VendorProductAdminResponse?>> Handle(
        GetAdminVendorProductQuery request,
        CancellationToken cancellationToken)
    {
        VendorProductRow? row = await repository.GetAdminVendorProductAsync(request.Id, cancellationToken);

        if (row is null)
        {
            return Result.Failure<VendorProductAdminResponse?>(VendorProductErrors.NotFound(request.Id));
        }

        IReadOnlyList<CatalogProductLookupItem> products =
            await catalogApi.LookupProductsAsync([row.ProductId], cancellationToken);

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
