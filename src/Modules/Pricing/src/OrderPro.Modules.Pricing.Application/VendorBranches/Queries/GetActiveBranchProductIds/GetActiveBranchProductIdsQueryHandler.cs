using OrderPro.Modules.Pricing.Application.VendorBranches.Queries;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProductIds;

internal sealed class GetActiveBranchProductIdsQueryHandler(
    IVendorBranchQueryRepository repository,
    ICatalogProductDirectoryApi catalogApi)
    : IQueryHandler<GetActiveBranchProductIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetActiveBranchProductIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] branchIds = [.. request.VendorBranchIds.Where(id => id != Guid.Empty).Distinct()];
        Guid[]? productIds = request.ProductIds is null
            ? null
            : [.. request.ProductIds.Where(id => id != Guid.Empty).Distinct()];
        if (branchIds.Length == 0 || productIds is { Length: 0 })
        {
            return Array.Empty<Guid>();
        }

        List<OfferProductRow> rows = await repository.GetActiveBranchProductIdsAsync(branchIds, request.VendorId, productIds, cancellationToken);

        if (rows.Count == 0)
        {
            return Array.Empty<Guid>();
        }

        // Catalog.Product.VendorId owns the product: offers under another
        // vendor (or without a valid owner) are not eligible.
        Guid[] distinctProductIds = [.. rows.Select(row => row.ProductId).Distinct()];
        IReadOnlyList<CatalogProductLookupItem> lookups =
            await catalogApi.LookupProductsAsync(distinctProductIds, cancellationToken);
        var ownerByProduct = lookups
            .Where(item => item.Id != Guid.Empty && item.IsActive)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().VendorId);

        Guid[] eligible =
        [
            .. rows
                .Where(row =>
                    ownerByProduct.GetValueOrDefault(row.ProductId) is Guid ownerId
                    && ownerId != Guid.Empty
                    && ownerId == row.VendorId)
                .Select(row => row.ProductId)
                .Distinct()
        ];
        return eligible;
    }

    internal sealed record OfferProductRow(Guid ProductId, Guid VendorId);
}
