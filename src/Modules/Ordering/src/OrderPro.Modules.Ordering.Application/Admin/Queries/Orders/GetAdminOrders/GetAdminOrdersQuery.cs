using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrders;

public sealed record GetAdminOrdersQuery(
    int Page,
    int PageSize,
    string? Status,
    Guid? CustomerId,
    string? Search = null,
    string? PaymentMethodId = null,
    string? DeliveryMethodId = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null) : IQuery<PaginatedResult<AdminOrderListItemResponse>>;
