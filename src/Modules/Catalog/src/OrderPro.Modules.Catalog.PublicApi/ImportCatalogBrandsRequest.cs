namespace OrderPro.Modules.Catalog.PublicApi;

public sealed record ImportCatalogBrandsRequest(IReadOnlyList<ImportCatalogBrandItem> Items);

public sealed record ImportCatalogBrandItem(
    Guid Id,
    int Action,
    string IdempotencyKey,
    string Name,
    string Slug,
    string? LatinName = null,
    string? ImagePath = null,
    int Priority = 0,
    bool IsActive = true,
    bool IsFavourite = false,
    string? OutSourceId = null);

public static class CatalogBrandImportActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
