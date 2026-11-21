using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;

public sealed record GetAdminVendorBranchesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    Guid? VendorId = null,
    bool? IsActive = null) : IQuery<PaginatedResult<VendorBranchAdminListItemResponse>>;
