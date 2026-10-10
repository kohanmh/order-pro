using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Finance.IntegrationEvents;

public sealed class InvoiceIssuanceRequestedIntegrationEvent : IntegrationEvent
{
    public InvoiceIssuanceRequestedIntegrationEvent(
        Guid id,
        DateTime occurredOnUtc,
        Guid orderId,
        Guid customerId,
        string currency,
        IReadOnlyCollection<InvoiceIssuanceRequestedLine> lines)
        : base(id, occurredOnUtc)
    {
        OrderId = orderId;
        CustomerId = customerId;
        Currency = currency;
        Lines = lines;
        CorrelationId = orderId;
    }

    public Guid OrderId { get; init; }
    public Guid CorrelationId { get; init; }
    public Guid CustomerId { get; init; }
    public string Currency { get; init; }
    public IReadOnlyCollection<InvoiceIssuanceRequestedLine> Lines { get; init; }
}

public sealed record InvoiceIssuanceRequestedLine(
    Guid OrderLineId,
    Guid ProductId,
    int Quantity,
    long UnitPriceMinorUnits,
    long DiscountMinorUnits = 0,
    decimal TaxPercent = 0,
    long TaxMinorUnits = 0,
    string ProductNameSnapshot = "",
    string ProductSkuSnapshot = "",
    string UnitSnapshot = "",
    string VendorNameSnapshot = "",
    long UnitCostMinorUnits = 0,
    string PricingSource = "",
    string PricingReference = "");
