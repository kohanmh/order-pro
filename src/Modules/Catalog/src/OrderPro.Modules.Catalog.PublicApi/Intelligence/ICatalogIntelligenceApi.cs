using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.PublicApi;

public sealed record CatalogIntelligenceProduct(
    Guid Id, string Name, string Slug, string Sku, decimal BasePrice, bool IsActive, DateTime CreatedAtUtc);
public sealed record CatalogIntelligencePage(
    IReadOnlyList<CatalogIntelligenceProduct> Items, int Page, int PageSize, int TotalCount);

public interface ICatalogIntelligenceApi
{
    Task<Result<CatalogIntelligencePage>> ListProductsAsync(int page, int pageSize, string searchTerm, CancellationToken cancellationToken = default);
    Task<Result<CatalogIntelligenceProduct>> GetProductAsync(Guid id, CancellationToken cancellationToken = default);
}
