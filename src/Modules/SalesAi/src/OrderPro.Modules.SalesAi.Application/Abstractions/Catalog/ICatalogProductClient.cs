namespace OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;

public interface ICatalogProductClient
{
    Task<IReadOnlySet<Guid>> FindExistingProductIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetProductNamesAsync(
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default);
}
