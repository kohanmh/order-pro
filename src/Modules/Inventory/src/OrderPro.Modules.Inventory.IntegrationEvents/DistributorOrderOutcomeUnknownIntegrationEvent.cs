using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Inventory.IntegrationEvents;

[PublishedIntegrationEvent(1)]
public sealed class DistributorOrderOutcomeUnknownIntegrationEvent : IntegrationEvent
{
    public DistributorOrderOutcomeUnknownIntegrationEvent(
        Guid id,
        DateTime occurredOnUtc,
        Guid eventId,
        Guid batchId,
        Guid orderId,
        Guid vendorOrderId,
        Guid vendorBranchId,
        string? externalOrderId,
        string? externalInvoiceId,
        string? externalInvoiceNumber,
        string? externalStatusCode)
        : base(id, occurredOnUtc)
    {
        EventId = eventId;
        BatchId = batchId;
        OrderId = orderId;
        VendorOrderId = vendorOrderId;
        VendorBranchId = vendorBranchId;
        ExternalOrderId = externalOrderId;
        ExternalInvoiceId = externalInvoiceId;
        ExternalInvoiceNumber = externalInvoiceNumber;
        ExternalStatusCode = externalStatusCode;
        CorrelationId = orderId;
    }

    public Guid EventId { get; init; }
    public Guid BatchId { get; init; }
    public Guid OrderId { get; init; }
    public Guid VendorOrderId { get; init; }
    public Guid VendorBranchId { get; init; }
    public string? ExternalOrderId { get; init; }
    public string? ExternalInvoiceId { get; init; }
    public string? ExternalInvoiceNumber { get; init; }
    public string? ExternalStatusCode { get; init; }
    public Guid CorrelationId { get; init; }
}
