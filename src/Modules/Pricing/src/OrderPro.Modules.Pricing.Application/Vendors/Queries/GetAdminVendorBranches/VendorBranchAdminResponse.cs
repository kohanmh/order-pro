using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;

public sealed record GetAdminVendorBranchesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<VendorBranchAdminResponse>>;

public sealed record VendorBranchAdminResponse(
    Guid Id,
    Guid VendorId,
    string Name,
    string Code,
    string? Phone,
    string? Address,
    bool IsActive,
    string RowVersion,
    IReadOnlyList<Guid> SupportedPaymentMethodIds,
    IReadOnlyList<Guid> SupportedDeliveryMethodIds);
