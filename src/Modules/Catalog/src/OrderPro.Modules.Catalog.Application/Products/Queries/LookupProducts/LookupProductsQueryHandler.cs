using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.LookupProducts;

internal sealed class LookupProductsQueryHandler(
    IProductLookupQueryRepository repository,
    IPricingQueryApi pricingApi,
    IStorageProvider storage)
    : IQueryHandler<LookupProductsQuery, IReadOnlyList<ProductLookupResponse>>
{
    public async Task<Result<IReadOnlyList<ProductLookupResponse>>> Handle(
        LookupProductsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ProductIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<ProductLookupResponse>>(
                Array.Empty<ProductLookupResponse>());
        }

        Guid[] distinctIds = request.ProductIds.Distinct().ToArray();

        IReadOnlyList<ProductLookupRow> rows = await repository.LookupAsync(distinctIds, cancellationToken);
        Result<IReadOnlyDictionary<Guid, string>> names = await ProductVendorNames.LoadAsync(
            pricingApi, rows.Select(row => row.VendorId), cancellationToken);
        if (names.IsFailure)
        {
            return Result.Failure<IReadOnlyList<ProductLookupResponse>>(names.Error);
        }

        ProductLookupResponse[] items =
        [
            .. rows.Select(row =>
            {
                string unit = row.Unit ?? string.Empty;
                return new ProductLookupResponse(
                    row.Id,
                    row.Name,
                    row.Sku,
                    row.Barcode,
                    row.BasePrice,
                    unit,
                    ProductUnitDisplay.ToFa(unit),
                    row.VendorId,
                    ProductVendorNames.Find(names.Value, row.VendorId),
                    row.IsActive,
                    SearchProductsImage.ToPublicPath(storage, row.ImagePath),
                    row.BrandId,
                    row.BrandName ?? string.Empty,
                    row.PiecesPerCarton);
            })
        ];

        return Result.Success<IReadOnlyList<ProductLookupResponse>>(items);
    }
}
