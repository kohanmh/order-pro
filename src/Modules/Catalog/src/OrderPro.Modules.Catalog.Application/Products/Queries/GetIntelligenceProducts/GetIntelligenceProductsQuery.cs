using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProducts;

public sealed record GetIntelligenceProductsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<IntelligenceProductResponse>>;

public sealed record IntelligenceProductResponse(
    Guid Id,
    string Name,
    string Slug,
    string Sku,
    string Barcode,
    Guid? BrandId,
    Guid? TaxRateId,
    string Description,
    string Unit,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    int PiecesPerCarton,
    decimal BasePrice,
    bool IsActive,
    bool IsFeatured,
    int SortOrder,
    string? OutsourceId,
    IReadOnlyList<Guid> CategoryIds,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string RowVersion);
