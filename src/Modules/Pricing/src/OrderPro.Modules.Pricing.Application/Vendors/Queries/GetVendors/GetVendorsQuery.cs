using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendors;

public sealed record GetVendorsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<VendorSummaryResponse>>;

public sealed record VendorSummaryResponse(Guid Id, string Name, string? ImagePath);
