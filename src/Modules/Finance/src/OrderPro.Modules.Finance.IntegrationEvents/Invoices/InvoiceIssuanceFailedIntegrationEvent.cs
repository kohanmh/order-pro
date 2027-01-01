using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Finance.IntegrationEvents;

[PublishedIntegrationEvent(1)]
public sealed class InvoiceIssuanceFailedIntegrationEvent : IntegrationEvent
{
    public InvoiceIssuanceFailedIntegrationEvent(
        Guid id,
        DateTime occurredOnUtc,
        Guid orderId,
        string reason)
        : base(id, occurredOnUtc)
    {
        OrderId = orderId;
        Reason = reason;
        CorrelationId = orderId;
    }

    public Guid OrderId { get; init; }

    public Guid CorrelationId { get; init; }

    public string Reason { get; init; }
}
