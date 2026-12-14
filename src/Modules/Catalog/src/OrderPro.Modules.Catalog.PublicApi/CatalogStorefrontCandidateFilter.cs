namespace OrderPro.Modules.Catalog.PublicApi;

/// <summary>
/// Batch filter + stock-first ordering for a precomputed storefront candidate id set.
/// Relative input order is kept inside each stock group unless <see cref="SortBy"/> is price.
/// </summary>
public sealed record CatalogStorefrontCandidateFilterRequest(
    IReadOnlyList<Guid> ProductIds,
    Guid StoreId,
    IReadOnlyList<Guid>? BrandIds = null,
    IReadOnlyList<Guid>? VendorIds = null,
    IReadOnlyList<Guid>? CategoryIds = null,
    string? SortBy = null,
    string? SortDirection = null);
