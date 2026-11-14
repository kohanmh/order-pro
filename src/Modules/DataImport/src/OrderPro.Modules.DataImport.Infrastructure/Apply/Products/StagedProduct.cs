namespace OrderPro.Modules.DataImport.Infrastructure.Apply.Products;

internal sealed partial class ProductsImportApplicator
{
    private sealed record StagedProduct(
        Guid Id,
        string Name,
        string Slug,
        string Sku,
        string? Barcode,
        Guid? BrandId,
        Guid? TaxRateId,
        string? Description,
        string Unit,
        int MinOrderQuantity,
        int MaxOrderQuantity,
        int PackSize,
        int PiecesPerCarton,
        decimal BasePrice,
        bool IsActive,
        bool IsFeatured,
        int SortOrder,
        string? SearchName,
        string? OutsourceId,
        Guid? VendorID,
        int DMLTypeID);
}
