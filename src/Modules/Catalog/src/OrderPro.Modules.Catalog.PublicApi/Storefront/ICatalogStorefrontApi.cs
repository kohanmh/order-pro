using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.PublicApi;

public static class CatalogStorefrontPermissions
{
    public const string Read = "customer-catalog:read";
}

public sealed record CatalogStorefrontRequest(Guid UserId, Guid CustomerId, Guid StoreId);
public sealed record CatalogStorefrontSearch(
    int Page, int PageSize, string SearchTerm, string? Category, Guid[] BrandIds, Guid[] VendorIds);
public sealed record CatalogStorefrontCard(
    Guid Id, string Name, string? BrandName, decimal Price, bool? InStock, bool? IsActive,
    string? Barcode, decimal DiscountPercent, decimal TaxPercent, int PiecesPerCarton);
public sealed record CatalogBrandDirectoryItem(Guid Id, string Name, string Slug);

/// <summary>Storefront reads with caller authentication, Catalog read permission, and visitor-store scoping.</summary>
public interface ICatalogStorefrontApi
{
    Task<Result<IReadOnlyList<CatalogStorefrontCard>>> SearchAsync(CatalogStorefrontRequest scope, CatalogStorefrontSearch request, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CatalogStorefrontCard>>> GetByIdsAsync(CatalogStorefrontRequest scope, IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default);
    Task<Result<CatalogStorefrontCard>> GetProductAsync(CatalogStorefrontRequest scope, Guid id, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CatalogStorefrontCard>>> GetSubstitutesAsync(CatalogStorefrontRequest scope, Guid id, int limit, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CatalogBrandDirectoryItem>>> SearchBrandsAsync(Guid userId, string term, CancellationToken cancellationToken = default);
}
