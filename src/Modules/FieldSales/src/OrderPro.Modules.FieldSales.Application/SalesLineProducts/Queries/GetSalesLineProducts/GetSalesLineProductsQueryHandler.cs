using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Queries;

internal sealed class GetSalesLineProductsQueryHandler(
    ISalesLineQueryRepository queries,
    ICatalogProductLookupClient catalog,
    IPricingAvailabilityApi pricing)
    : IQueryHandler<GetSalesLineProductsQuery, IReadOnlyList<SalesLineProductResponse>>
{
    public async Task<Result<IReadOnlyList<SalesLineProductResponse>>> Handle(
        GetSalesLineProductsQuery request,
        CancellationToken cancellationToken)
    {
        List<SalesLineProductRow> rows = await queries.GetSalesLineProductsAsync(request, cancellationToken);
        if (rows.Count == 0)
        {
            return Array.Empty<SalesLineProductResponse>();
        }

        if (request.VendorBranchId is Guid vendorBranchId)
        {
            Guid[] productIds = [.. rows.Select(row => row.ProductId).Distinct()];
            IReadOnlyList<Guid> activeIds = await pricing.GetActiveProductIdsForBranchesAsync(
                [vendorBranchId],
                productIds,
                cancellationToken);
            HashSet<Guid> allowed = [.. activeIds];
            rows = [.. rows.Where(row => allowed.Contains(row.ProductId))];
            if (rows.Count == 0)
            {
                return Array.Empty<SalesLineProductResponse>();
            }
        }

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products = await catalog.GetByIdsAsync(
            [.. rows.Select(row => row.ProductId)],
            request.AccessToken,
            cancellationToken);

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        IEnumerable<SalesLineProductRow> visible = rows;
        if (term.Length > 0)
        {
            visible = rows.Where(row =>
            {
                SalesLineProductItemResponse product = ToProduct(row.ProductId, products);
                return product.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || product.Sku.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || product.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                    || row.SalesLineId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase);
            });
        }

        return visible
            .GroupBy(row => row.SalesLineId)
            .Select(group => new SalesLineProductResponse(
                group.Key,
                group.Select(row => ToProduct(row.ProductId, products)).ToList()))
            .ToList();
    }

    private static SalesLineProductItemResponse ToProduct(
        Guid productId,
        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products)
    {
        if (products.TryGetValue(productId, out CatalogProductLookupItem? item))
        {
            return new SalesLineProductItemResponse(item.Id, item.Name, item.Sku);
        }

        return new SalesLineProductItemResponse(productId, string.Empty, string.Empty);
    }


}
