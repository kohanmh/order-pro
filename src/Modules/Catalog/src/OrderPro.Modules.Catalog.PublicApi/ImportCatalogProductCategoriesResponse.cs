namespace OrderPro.Modules.Catalog.PublicApi;

public sealed record ImportCatalogProductCategoriesResponse(
    IReadOnlyList<ImportCatalogProductCategoryItemResult> Results);

public sealed record ImportCatalogProductCategoryItemResult(
    Guid Id,
    bool Succeeded,
    string? ErrorCode = null);
