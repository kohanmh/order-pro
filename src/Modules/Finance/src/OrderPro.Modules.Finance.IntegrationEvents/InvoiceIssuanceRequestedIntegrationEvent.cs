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
        IReadOnlyCollection<InvoiceIssuanceRequestedLine> lines,
        string customerNameSnapshot = "",
        string storeNameSnapshot = "",
        string vendorNameSnapshot = "",
        string customerNationalCodeSnapshot = "",
        string customerEconomicCodeSnapshot = "",
        string customerAddressSnapshot = "",
        string customerPostalCodeSnapshot = "",
        string storeAddressSnapshot = "",
        DateOnly? dueDate = null)
        : base(id, occurredOnUtc)
    {
        OrderId = orderId;
        CustomerId = customerId;
        Currency = currency;
        Lines = lines;
        CustomerNameSnapshot = customerNameSnapshot;
        StoreNameSnapshot = storeNameSnapshot;
        VendorNameSnapshot = vendorNameSnapshot;
        CustomerNationalCodeSnapshot = customerNationalCodeSnapshot;
        CustomerEconomicCodeSnapshot = customerEconomicCodeSnapshot;
        CustomerAddressSnapshot = customerAddressSnapshot;
        CustomerPostalCodeSnapshot = customerPostalCodeSnapshot;
        StoreAddressSnapshot = storeAddressSnapshot;
        DueDate = dueDate;
        CorrelationId = orderId;
    }

    public Guid OrderId { get; init; }
    public Guid CorrelationId { get; init; }
    public Guid CustomerId { get; init; }
    public string Currency { get; init; }
    public IReadOnlyCollection<InvoiceIssuanceRequestedLine> Lines { get; init; }
    public string CustomerNameSnapshot { get; init; }
    public string StoreNameSnapshot { get; init; }
    public string VendorNameSnapshot { get; init; }
    public string CustomerNationalCodeSnapshot { get; init; }
    public string CustomerEconomicCodeSnapshot { get; init; }
    public string CustomerAddressSnapshot { get; init; }
    public string CustomerPostalCodeSnapshot { get; init; }
    public string StoreAddressSnapshot { get; init; }
    public DateOnly? DueDate { get; init; }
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
