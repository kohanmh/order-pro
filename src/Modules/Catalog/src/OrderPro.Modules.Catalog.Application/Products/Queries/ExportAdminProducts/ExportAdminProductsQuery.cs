using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.ExportAdminProducts;

public sealed record ProductExportResponse(
    string Name,
    string Slug,
    string Sku,
    string Barcode,
    string? BrandName,
    string Description,
    string Unit,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    int PiecesPerCarton,
    decimal Price,
    bool IsActive,
    bool IsFeatured,
    int SortOrder);

public sealed record ExportAdminProductsQuery(
    string SearchTerm = "",
    bool? HasImage = null,
    Guid? CategoryId = null,
    Guid? BrandId = null,
    Guid? TaxRateId = null,
    bool? IsActive = null,
    string? Unit = null,
    string? CategoryIds = null,
    string? Sku = null,
    string? Barcode = null,
    Guid? VendorId = null) : IQuery<IReadOnlyList<ProductExportResponse>>;
