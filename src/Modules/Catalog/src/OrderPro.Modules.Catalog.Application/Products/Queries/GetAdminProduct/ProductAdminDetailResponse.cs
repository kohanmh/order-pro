using System.Text.Json.Serialization;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProduct;

public sealed record ProductAdminNamedRef(Guid Id, string Name);

public sealed record ProductAdminDetailResponse(
    Guid Id,
    string Name,
    string Slug,
    string Sku,
    string Barcode,
    string Description,
    string Unit,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    int PiecesPerCarton,
    decimal Price,
    decimal ConsumerPrice,
    bool IsActive,
    bool IsFeatured,
    int SortOrder,
    string? OutsourceId,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string RowVersion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    ProductAdminNamedRef? Brand,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    ProductAdminNamedRef? TaxRate,
    IReadOnlyList<ProductAdminNamedRef> ProductCategories,
    IReadOnlyList<ProductAdminNamedRef> CustomerCategories,
    IReadOnlyList<ProductAdminNamedRef> StoreCategories,
    Guid? BrandId,
    Guid? TaxRateId,
    IReadOnlyList<Guid> CategoryIds,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    ProductEffectiveTaxResponse? EffectiveTax,
    IReadOnlyList<ProductImageCardResponse> Images);
