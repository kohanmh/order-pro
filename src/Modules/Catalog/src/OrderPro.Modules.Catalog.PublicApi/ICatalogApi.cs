using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.PublicApi;

public interface ICatalogApi
{
    Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
        Guid productId,
        Guid customerId,
        Guid storeId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ImportCatalogProductsResponse> ImportProductsAsync(
        ImportCatalogProductsRequest request,
        CancellationToken cancellationToken = default);

    Task<ImportCatalogBrandsResponse> ImportBrandsAsync(
        ImportCatalogBrandsRequest request,
        CancellationToken cancellationToken = default);

    Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(
        ImportCatalogCategoriesRequest request,
        CancellationToken cancellationToken = default);

    Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(
        ImportCatalogProductCategoriesRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);
}
