namespace OrderPro.Modules.Catalog.PublicApi;

public sealed record ImportCatalogProductCategoriesRequest(
    IReadOnlyList<ImportCatalogProductCategoryItem> Items);

public sealed record ImportCatalogProductCategoryItem(
    Guid Id,
    int Action,
    string IdempotencyKey,
    Guid ProductId,
    Guid CategoryId);

public static class CatalogProductCategoryImportActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
