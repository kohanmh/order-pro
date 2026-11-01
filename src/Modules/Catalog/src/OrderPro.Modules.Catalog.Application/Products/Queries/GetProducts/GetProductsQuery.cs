using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

public sealed record GetProductsQuery(
    int Page,
    int PageSize,
    string SearchTerm,
    string? CategorySlug,
    string? BrandSlug,
    Guid? VendorId,
    string? SortBy,
    string? SortDirection,
    Guid CustomerId,
    Guid StoreId,
    Guid UserId,
    IReadOnlySet<Guid>? VisitorProductIds = null) : IQuery<PaginatedResult<ProductCardResponse>>;
