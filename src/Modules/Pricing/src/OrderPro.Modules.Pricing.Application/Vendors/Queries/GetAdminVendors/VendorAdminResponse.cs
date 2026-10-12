using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendors;

public sealed record GetAdminVendorsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    bool? IsActive = null) : IQuery<PaginatedResult<VendorAdminResponse>>;

public sealed record VendorAdminResponse(
    Guid Id,
    string Name,
    string Code,
    string? Phone,
    string? Address,
    string? EconomicCode,
    string? ImagePath,
    bool IsActive,
    DateTime CreatedAtUtc,
    string RowVersion);
