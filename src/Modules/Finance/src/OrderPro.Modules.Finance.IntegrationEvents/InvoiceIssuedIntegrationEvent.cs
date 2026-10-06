using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Finance.IntegrationEvents;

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
    }

    public Guid OrderId { get; init; }

    public Guid CorrelationId => OrderId;

    public Guid InvoiceId { get; init; }
}
