using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;

public sealed record GetAdminVendorBranchesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    Guid? VendorId = null,
    bool? IsActive = null) : IQuery<PaginatedResult<VendorBranchAdminResponse>>;

public sealed record VendorBranchAdminMethodResponse(Guid Id, string Name);

public sealed record VendorBranchAdminNamedRef(Guid Id, string Name);

public sealed record VendorBranchAdminResponse(
    Guid Id,
    VendorBranchAdminNamedRef Vendor,
    string Name,
    string Code,
    string? Phone,
    string? Address,
    bool IsActive,
    string RowVersion,
    IReadOnlyList<VendorBranchAdminMethodResponse> SupportedPaymentMethods,
    IReadOnlyList<VendorBranchAdminMethodResponse> SupportedDeliveryMethods);
