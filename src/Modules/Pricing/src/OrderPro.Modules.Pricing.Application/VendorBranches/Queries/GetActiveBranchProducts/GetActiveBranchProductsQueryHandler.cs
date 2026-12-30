using OrderPro.Modules.Pricing.Application.VendorBranches.Queries;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProducts;

internal sealed class GetActiveBranchProductsQueryHandler(
    IVendorBranchQueryRepository repository,
    ICatalogProductDirectoryApi catalogApi)
    : IQueryHandler<GetActiveBranchProductsQuery, IReadOnlyList<ActiveBranchProductResponse>>
{
    public async Task<Result<IReadOnlyList<ActiveBranchProductResponse>>> Handle(
        GetActiveBranchProductsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] branchIds =
        [
            .. (request.VendorBranchIds ?? [])
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        if (branchIds.Length == 0)
        {
            return Array.Empty<ActiveBranchProductResponse>();
        }

        Guid[]? productIds = request.ProductIds is null
            ? null
            :
            [
                .. request.ProductIds
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        if (request.ProductIds is not null && productIds!.Length == 0)
        {
            return Array.Empty<ActiveBranchProductResponse>();
        }

        List<ActiveBranchProductResponse> products = await repository.GetActiveBranchProductsAsync(branchIds, request.VendorProductId, productIds, cancellationToken);

        if (products.Count == 0)
        {
            return products;
        }

        // Catalog.Product.VendorId owns the product: offers under another
        // vendor (or without a valid owner) are not orderable/display-eligible.
        Guid[] distinctProductIds = [.. products.Select(product => product.ProductId).Distinct()];
        var lookups = new List<CatalogProductLookupItem>(distinctProductIds.Length);
        foreach (Guid[] batch in distinctProductIds.Chunk(500))
        {
            IReadOnlyList<CatalogProductLookupItem> batchLookups =
                await catalogApi.LookupProductsAsync(batch, cancellationToken);
            lookups.AddRange(batchLookups);
        }
        var ownerByProduct = lookups
            .Where(item => item.Id != Guid.Empty && item.IsActive)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().VendorId);

        List<ActiveBranchProductResponse> eligible =
        [
            .. products.Where(product =>
                ownerByProduct.GetValueOrDefault(product.ProductId) is Guid ownerId
                && ownerId != Guid.Empty
                && ownerId == product.VendorId)
        ];
        return eligible;
    }
}
