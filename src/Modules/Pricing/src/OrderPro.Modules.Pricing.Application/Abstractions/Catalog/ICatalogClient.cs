namespace OrderPro.Modules.Pricing.Application.Abstractions.Catalog;

public interface ICatalogClient
{
    Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductLookupDto>> SearchProductsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default);
}
