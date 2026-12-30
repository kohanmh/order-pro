namespace OrderPro.Modules.Catalog.PublicApi;

public interface ICatalogProductDirectoryApi
{
    Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CatalogProductDisplayLookup>> LookupProductDisplaysAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<CatalogProductDisplayLookup>>([]);

    Task<IReadOnlyList<Guid>> SearchProductIdsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    Task<IReadOnlyList<Guid>> SearchProductIdsAsync(
        string searchTerm,
        bool includeInactive,
        CancellationToken cancellationToken = default) =>
        SearchProductIdsAsync(searchTerm, cancellationToken);
}
