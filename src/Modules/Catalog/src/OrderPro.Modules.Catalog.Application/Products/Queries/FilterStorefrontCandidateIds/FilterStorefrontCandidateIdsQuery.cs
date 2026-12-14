using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.FilterStorefrontCandidateIds;

/// <summary>
/// Filters a candidate id set by brand/vendor/category, then applies global
/// stock-first ordering (and optional price sort) before the caller pages.
/// When <paramref name="SortBy"/> is not price, relative input order is kept
/// inside each stock group so discount ranking survives.
/// </summary>
public sealed record FilterStorefrontCandidateIdsQuery(
    IReadOnlyList<Guid> ProductIds,
    Guid StoreId,
    IReadOnlyList<Guid>? BrandIds = null,
    IReadOnlyList<Guid>? VendorIds = null,
    IReadOnlyList<Guid>? CategoryIds = null,
    string? SortBy = null,
    string? SortDirection = null) : IQuery<IReadOnlyList<Guid>>;
