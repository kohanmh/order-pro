namespace OrderPro.Modules.Pricing.Application.Abstractions.Catalog;

public interface ICatalogClient
{
    Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        Guid? customerId = null,
        Guid? storeId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Registered catalog.Products.BasePrice (tax-inclusive list), via products/lookup.
    /// Not the storefront card display net exposed as basePrice on by-ids.
    /// </summary>
    Task<IReadOnlyList<ProductLookupDto>> LookupProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductLookupDto>> SearchProductsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default);

}
