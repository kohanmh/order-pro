namespace OrderPro.Modules.Catalog.PublicApi;

public sealed record ImportCatalogProductsResponse(
    IReadOnlyList<ImportCatalogProductItemResult> Results);

public sealed record ImportCatalogProductItemResult(
    Guid Id,
    bool Succeeded,
    string? ErrorCode = null);
