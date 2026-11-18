namespace OrderPro.Modules.Engagement.Application.Abstractions.Catalog;

public sealed record CatalogCategoryParentDto(
    Guid Id,
    string Name,
    CatalogCategoryParentDto? Parent = null);

public sealed record CatalogCategoryLookupDto(
    Guid Id,
    string Name,
    CatalogCategoryParentDto? Parent = null);

public interface ICatalogClient
{
    Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetCategoryNamesAsync(
        IReadOnlyCollection<Guid> categoryIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CatalogCategoryLookupDto>> GetCategoriesAsync(
        IReadOnlyCollection<Guid> categoryIds,
        CancellationToken cancellationToken = default);
}
