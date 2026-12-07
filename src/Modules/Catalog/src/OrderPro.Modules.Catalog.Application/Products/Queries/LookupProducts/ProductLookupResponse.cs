namespace OrderPro.Modules.Catalog.Application.Products.Queries.LookupProducts;

public sealed record ProductLookupResponse(
    Guid Id,
    string Name,
    string Sku,
    string Barcode,
    decimal BasePrice,
    string Unit,
    string DisplayUnit,
    Guid? VendorId = null,
    string VendorName = "",
    bool IsActive = true);