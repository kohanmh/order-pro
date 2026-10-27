using System.Text.Json.Serialization;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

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
    decimal ConsumerPrice,
    bool IsActive,
    bool IsFeatured,
    string RowVersion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    string? ImagePath,
    IReadOnlyList<ProductAdminCategoryResponse> Categories,
    ProductAdminBrandResponse? Brand,
    ProductAdminTaxRateResponse? TaxRate,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    ProductEffectiveTaxResponse? EffectiveTax);
