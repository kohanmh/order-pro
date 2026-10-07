using System.Text.Json.Serialization;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

public sealed record ProductAdminCategoryResponse(Guid Id, string Name);

public sealed record ProductAdminBrandResponse(Guid Id, string Name);

public sealed record ProductAdminTaxRateResponse(Guid Id, string Name, decimal Percent);

public sealed record ProductAdminResponse(
    Guid Id,
    string Name,
    string Sku,
    string Unit,
    int PackSize,
    int PiecesPerCarton,
    decimal Price,
    bool IsActive,
    bool IsFeatured,
    string RowVersion,
    IReadOnlyList<ProductAdminCategoryResponse> Categories,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    ProductAdminBrandResponse? Brand,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    ProductAdminTaxRateResponse? TaxRate);
