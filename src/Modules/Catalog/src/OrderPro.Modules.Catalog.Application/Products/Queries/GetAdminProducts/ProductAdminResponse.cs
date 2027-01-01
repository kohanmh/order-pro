using System.Text.Json.Serialization;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

public sealed record ProductAdminBrandResponse(Guid Id, string Name);

public sealed record ProductAdminTaxRateResponse(Guid Id, string Name, decimal Percent);

public sealed record ProductAdminVendorResponse(Guid Id, string Name);

public sealed record ProductAdminResponse(
    Guid Id,
    string Name,
    string Sku,
    string Barcode,
    string DisplayUnit,
    int PackSize,
    decimal Price,
    bool IsActive,
    bool IsFeatured,
    string RowVersion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    string? ImagePath,
    ProductAdminBrandResponse? Brand,
    ProductAdminTaxRateResponse? TaxRate,
    IReadOnlyList<ProductAdminVendorResponse> Vendors);
