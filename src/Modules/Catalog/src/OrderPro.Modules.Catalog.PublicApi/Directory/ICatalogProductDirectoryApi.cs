using OrderPro.BuildingBlocks.Domain;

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

    async Task<Result<IReadOnlyList<CatalogProductLookupItem>>> LookupProductsResultAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        Result.Success(await LookupProductsAsync(productIds, cancellationToken));

    Task<Result<IReadOnlyList<CatalogProductLookupItem>>> LookupActiveOwnedProductsAsync(
        IReadOnlyCollection<Guid> vendorIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<CatalogProductLookupItem>>(
            Error.Problem("Catalog.OwnedProductsUnavailable", "مالکیت محصولات قابل تعیین نیست.")));
}
