

namespace OrderPro.Modules.Ordering.Application.Abstractions.Catalog;

public sealed record CatalogProductLookupItem(
    Guid Id,
    string Name,
    string Sku,
    string Unit = "",
    string DisplayUnit = "");

public interface ICatalogProductLookupClient
{
    Task<IReadOnlyDictionary<Guid, CatalogProductLookupItem>> GetByIdsAsync(
        IReadOnlyList<Guid> productIds,
        string accessToken,
        CancellationToken cancellationToken);
}
