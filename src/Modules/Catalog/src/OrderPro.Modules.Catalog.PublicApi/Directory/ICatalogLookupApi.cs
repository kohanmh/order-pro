using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.PublicApi;

public sealed record CatalogLookupProduct(Guid Id, string Name, string Sku, string Barcode, string Unit, string DisplayUnit);
public sealed record CatalogLookupCategoryParent(Guid Id, string Name, CatalogLookupCategoryParent? Parent);
public sealed record CatalogLookupCategory(Guid Id, string Name, CatalogLookupCategoryParent? Parent);

/// <summary>Directory lookup with the same query semantics as the authenticated lookup endpoints.</summary>
public interface ICatalogLookupApi
{
    Task<Result<IReadOnlyList<CatalogLookupProduct>>> LookupProductDetailsAsync(
        IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CatalogLookupCategory>>> LookupCategoriesAsync(
        IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default);
}
