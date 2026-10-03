namespace OrderPro.Modules.Inventory.Application.Abstractions.Catalog;

public sealed record ProductLookupDto(Guid Id, string Name);

public interface ICatalogClient
{
    Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);
}
