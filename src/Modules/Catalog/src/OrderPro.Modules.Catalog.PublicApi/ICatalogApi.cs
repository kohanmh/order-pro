namespace OrderPro.Modules.Catalog.PublicApi;

public interface ICatalogApi
{
    Task<ImportCatalogProductsResponse> ImportProductsAsync(
        ImportCatalogProductsRequest request,
        CancellationToken cancellationToken = default);
}
