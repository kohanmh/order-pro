using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.ImportProducts;

public sealed record ImportProductsCommand(IReadOnlyList<ImportProductItem> Items)
    : ICommand<ImportProductsResult>;

public sealed record ImportProductItem(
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

public sealed record ImportProductsResult(IReadOnlyList<ImportProductItemResult> Results);

public sealed record ImportProductItemResult(Guid Id, bool Succeeded, string? ErrorCode = null);

public static class ImportProductActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
