namespace OrderPro.Modules.Pricing.Application.Abstractions.Catalog;

public interface ICatalogClient
{
    Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        Guid? customerId = null,
        Guid? storeId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductLookupDto>> SearchProductsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default);

}
