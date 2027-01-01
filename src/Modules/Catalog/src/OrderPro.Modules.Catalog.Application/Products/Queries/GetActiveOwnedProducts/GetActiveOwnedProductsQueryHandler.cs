using System.Text.Json;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetActiveOwnedProducts;

internal sealed class GetActiveOwnedProductsQueryHandler(IProductLookupQueryRepository repository)
    : IQueryHandler<GetActiveOwnedProductsQuery, IReadOnlyList<OwnedProductResponse>>
{
    public async Task<Result<IReadOnlyList<OwnedProductResponse>>> Handle(
        GetActiveOwnedProductsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] vendorIds =
        [
            .. (request.VendorIds ?? [])
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        if (vendorIds.Length == 0)
        {
            return Array.Empty<OwnedProductResponse>();
        }

        return Result.Success(await repository.GetActiveOwnedProductsAsync(vendorIds, cancellationToken));
    }
}
