namespace OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;

public interface ICatalogProductClient
{
    Task<IReadOnlySet<Guid>> FindExistingProductIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);
}
