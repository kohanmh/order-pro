namespace OrderPro.Modules.FieldSales.Application.Abstractions.Catalog;

public sealed record CatalogProductLookupItem(Guid Id, string Name, string Sku);

public interface ICatalogProductLookupClient
{
    Task<IReadOnlyDictionary<Guid, CatalogProductLookupItem>> GetByIdsAsync(
        IReadOnlyList<Guid> productIds,
        string accessToken,
        CancellationToken cancellationToken);
}
