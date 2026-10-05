using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Invoices.Events;

public sealed class InvoiceIssuedDomainEvent(Guid invoiceId, Guid orderId) : DomainEvent
{
    public Guid InvoiceId { get; init; } = invoiceId;
    public Guid OrderId { get; init; } = orderId;
}
