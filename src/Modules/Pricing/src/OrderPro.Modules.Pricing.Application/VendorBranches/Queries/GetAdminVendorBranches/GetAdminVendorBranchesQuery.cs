using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetAdminVendorBranches;

public sealed record GetAdminVendorBranchesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    Guid? VendorId = null,
    bool? IsActive = null) : IQuery<PaginatedResult<VendorBranchItemResponse>>;
