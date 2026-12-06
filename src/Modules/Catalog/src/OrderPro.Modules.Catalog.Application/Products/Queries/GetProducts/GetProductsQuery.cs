using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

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
    IReadOnlySet<Guid>? VisitorProductIds = null,
    Guid? VisitorVendorBranchId = null,
    Guid? SectionId = null) : IQuery<PaginatedResult<GetProductsItemResponse>>;
