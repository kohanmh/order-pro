namespace OrderPro.Modules.Inventory.Application.Abstractions.Catalog;

public sealed record ProductLookupDto(Guid Id, string Name, string Sku = "", string Barcode = "");

public interface ICatalogClient
{
    Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> SearchProductIdsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default);
}
