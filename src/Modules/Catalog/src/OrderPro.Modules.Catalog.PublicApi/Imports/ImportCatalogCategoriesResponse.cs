namespace OrderPro.Modules.Catalog.PublicApi;

public sealed record ImportCatalogCategoriesResponse(
    IReadOnlyList<ImportCatalogCategoryItemResult> Results);

public sealed record ImportCatalogCategoryItemResult(
    Guid Id,
    bool Succeeded,
    string? ErrorCode = null);
