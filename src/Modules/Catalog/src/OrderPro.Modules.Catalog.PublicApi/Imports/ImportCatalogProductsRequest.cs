namespace OrderPro.Modules.Catalog.PublicApi;

public sealed record ImportCatalogProductsRequest(IReadOnlyList<ImportCatalogProductItem> Items);

public sealed record ImportCatalogProductItem(
    Guid Id,
    int Action,
    string IdempotencyKey,
    string Name,
    string Slug,
    string Sku,
    string Unit,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    int PiecesPerCarton,
    decimal Price,
    string? Barcode = null,
    string? Description = null,
    bool IsActive = false,
    bool IsFeatured = false,
    int SortOrder = 0,
    string? OutsourceId = null,
    Guid? VendorId = null);

public static class CatalogProductImportActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
