using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetVendorBranchAccessRequests;

public sealed record GetVendorBranchAccessRequestsQuery(
    int? Page,
    int PageSize,
    VendorBranchAccessRequestStatus? Status,
    string? TagCode,
    string? VendorCode,
    string? StoreName) : IQuery<PaginatedResult<VendorBranchAccessRequestItem>>;
