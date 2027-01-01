using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;

public interface ICatalogProductClient
{
    Task<IReadOnlySet<Guid>> FindExistingProductIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Catalog existence only. A failed lookup stays a failure and is not an empty catalog.
    /// </summary>
    Task<Result<IReadOnlySet<Guid>>> LookupExistingProductIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetProductNamesAsync(
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default);
}
