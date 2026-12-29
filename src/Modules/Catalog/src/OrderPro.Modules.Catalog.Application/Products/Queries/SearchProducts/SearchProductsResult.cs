using System.Text.Json.Serialization;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;

public sealed record SearchProductsResponse(
    IReadOnlyList<ProductResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record ProductResponse(
    Guid Id,
    string Name,
    string Sku = "",
    string Barcode = "",
    Guid? VendorId = null,
    string VendorName = "",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    string? ImagePath = null,
    Guid? BrandId = null,
    string BrandName = "",
    int PiecesPerCarton = 0);
