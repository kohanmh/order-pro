using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Invoices.Events;

public sealed class InvoiceIssuanceFailedDomainEvent(Guid orderId, string reason) : DomainEvent
{
    public Guid OrderId { get; init; } = orderId;
    public string Reason { get; init; } = reason;
}
