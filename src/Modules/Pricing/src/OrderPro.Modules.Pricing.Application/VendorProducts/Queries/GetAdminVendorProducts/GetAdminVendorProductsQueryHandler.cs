using OrderPro.Modules.Pricing.Application.VendorProducts.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProducts;

internal sealed class GetAdminVendorProductsQueryHandler(IVendorProductQueryRepository repository, ICatalogProductDirectoryApi catalogApi)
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

        (int totalCount, List<VendorProductListRow> rows) = await repository.GetAdminVendorProductsAsync(term, matchedProductIds, vendorId, branchId, request.IsActive, page, pageSize, cancellationToken);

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