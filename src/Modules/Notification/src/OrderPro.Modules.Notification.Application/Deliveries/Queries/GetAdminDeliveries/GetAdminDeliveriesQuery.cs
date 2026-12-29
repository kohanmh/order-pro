using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Notification.Application.Deliveries.Queries.GetAdminDeliveries;

public sealed record GetAdminDeliveriesQuery(
    int Page,
    int PageSize,
    string? Channel,
    string? Status,
    string? CorrelationId,
    DateTime? FromUtc,
    DateTime? ToUtc,
    string SearchTerm = "") : IQuery<PaginatedResult<DeliveryAdminResponse>>;
