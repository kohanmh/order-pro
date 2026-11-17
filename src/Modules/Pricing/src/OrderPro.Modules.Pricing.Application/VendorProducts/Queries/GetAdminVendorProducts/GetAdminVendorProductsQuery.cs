using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProducts;

public sealed record GetAdminVendorProductsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    Guid? VendorId = null,
    Guid? BranchId = null,
    bool? IsActive = null) : IQuery<PaginatedResult<VendorProductAdminItemResponse>>;
