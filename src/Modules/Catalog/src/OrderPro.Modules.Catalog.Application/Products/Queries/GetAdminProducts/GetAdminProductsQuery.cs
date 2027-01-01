using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

public sealed record GetAdminProductsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    bool? HasImage = null,
    Guid? CategoryId = null,
    Guid? BrandId = null,
    Guid? TaxRateId = null,
    bool? IsActive = null,
    string? Unit = null,
    string? CategoryIds = null,
    string? SortBy = null,
    string? SortDirection = null,
    string? Sku = null,
    string? Barcode = null,
    Guid? VendorId = null) : IQuery<PaginatedResult<ProductAdminResponse>>;
