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
    DateTime? ToUtc) : IQuery<PaginatedResult<DeliveryAdminResponse>>;

public sealed record DeliveryAdminResponse(
    Guid Id,
    string Channel,
    string Status,
    Guid? UserId,
    string Provider,
    string? CorrelationId,
    string ExternalId,
    string ErrorCode,
    string Purpose,
    string Destination,
    int AttemptCount,
    DateTime? NextAttemptAtUtc,
    string? LastError,
    DateTime CreatedAtUtc);
