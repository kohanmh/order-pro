namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

/// <summary>
/// Admin product list filters. List, export, and selection share them, so
/// "select all matching" and the export cover exactly the rows of the list.
/// </summary>
internal sealed record AdminProductListFilter(
    string SearchTerm,
    bool? HasImage,
    Guid? CategoryId,
    string? CategoryIds,
    Guid? BrandId,
    Guid? TaxRateId,
    bool? IsActive,
    string? Sku,
    string? Barcode,
    Guid? VendorId);
