using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfiles;

public sealed record VisitorNamedRef(Guid Id, string Name);

public sealed record VisitorProfileListItemResponse(
    Guid Id,
    VisitorNamedRef User,
    string Code,
    VisitorNamedRef? Supervisor,
    VisitorNamedRef? SalesLine,
    Guid? VendorBranchId,
    string? VendorBranchName,
    string? VendorBranchCode,
    decimal? OutSourceId,
    bool IsActive,
    DateTime CreatedAtUtc,
    string RowVersion);

public sealed record GetVisitorProfilesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    string AccessToken = "",
    Guid? VendorBranchId = null,
    bool? IsActive = null)
    : IQuery<PaginatedResult<VisitorProfileListItemResponse>>;
