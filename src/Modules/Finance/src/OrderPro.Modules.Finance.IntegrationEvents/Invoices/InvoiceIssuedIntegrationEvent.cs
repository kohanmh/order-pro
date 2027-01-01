using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Finance.IntegrationEvents;

[PublishedIntegrationEvent(1)]
public sealed class InvoiceIssuedIntegrationEvent : IntegrationEvent
{
    public InvoiceIssuedIntegrationEvent(
        Guid id,
        DateTime occurredOnUtc,
        Guid orderId,
        Guid invoiceId)
        : base(id, occurredOnUtc)
    {
        OrderId = orderId;
        InvoiceId = invoiceId;
        CorrelationId = orderId;
    }

    public Guid OrderId { get; init; }

    public Guid CorrelationId { get; init; }

    public Guid InvoiceId { get; init; }
}
