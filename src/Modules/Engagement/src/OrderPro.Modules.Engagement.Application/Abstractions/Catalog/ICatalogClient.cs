namespace OrderPro.Modules.Engagement.Application.Abstractions.Catalog;

public interface ICatalogClient
{
    Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);
}
