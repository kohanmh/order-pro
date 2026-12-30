namespace OrderPro.Modules.Catalog.PublicApi;

public sealed record ImportCatalogBrandsResponse(
    IReadOnlyList<ImportCatalogBrandItemResult> Results);

public sealed record ImportCatalogBrandItemResult(
    Guid Id,
    bool Succeeded,
    string? ErrorCode = null);
