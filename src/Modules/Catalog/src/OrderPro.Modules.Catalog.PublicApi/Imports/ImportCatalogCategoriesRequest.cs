namespace OrderPro.Modules.Catalog.PublicApi;

public sealed record ImportCatalogCategoriesRequest(IReadOnlyList<ImportCatalogCategoryItem> Items);

public sealed record ImportCatalogCategoryItem(
    Guid Id,
    int Action,
    string IdempotencyKey,
    string Name,
    string Slug,
    Guid? ParentId = null,
    string? ImagePath = null,
    int SortOrder = 0,
    Guid? TaxRateId = null,
    bool IsActive = true);

public static class CatalogCategoryImportActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
