using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;

public sealed record GetVendorOrdersQuery(
    int Page,
    int PageSize,
    Guid? OrderId,
    Guid? VendorBranchId,
    string? Status,
    string AccessToken,
    string SearchTerm = "") : IQuery<PaginatedResult<VendorOrderListItemResponse>>;
