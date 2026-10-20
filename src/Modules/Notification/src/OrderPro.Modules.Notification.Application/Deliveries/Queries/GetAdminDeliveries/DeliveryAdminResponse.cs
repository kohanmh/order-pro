namespace OrderPro.Modules.Notification.Application.Deliveries.Queries.GetAdminDeliveries;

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
