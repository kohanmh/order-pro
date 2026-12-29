using System.Text.Json.Serialization;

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
    bool IsActive = true,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    string? ImagePath = null,
    Guid? BrandId = null,
    string BrandName = "",
    int PiecesPerCarton = 0);
