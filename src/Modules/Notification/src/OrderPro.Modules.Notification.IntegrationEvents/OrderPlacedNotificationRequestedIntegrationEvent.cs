using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Notification.IntegrationEvents;

public sealed class OrderPlacedNotificationRequestedIntegrationEvent : IntegrationEvent
{
    public OrderPlacedNotificationRequestedIntegrationEvent(
        Guid id,
        DateTime occurredOnUtc,
        Guid orderId,
        Guid userId,
        long totalMinorUnits,
        string currency)
        : base(id, occurredOnUtc)
    {
        OrderId = orderId;
        UserId = userId;
        TotalMinorUnits = totalMinorUnits;
        Currency = currency;
        CorrelationId = orderId;
    }

    public Guid OrderId { get; init; }
    public Guid CorrelationId { get; init; }
    public Guid UserId { get; init; }
    public long TotalMinorUnits { get; init; }
    public string Currency { get; init; }
}
