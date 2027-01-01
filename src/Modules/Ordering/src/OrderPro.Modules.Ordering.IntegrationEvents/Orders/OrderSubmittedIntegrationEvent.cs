using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Ordering.IntegrationEvents;

[PublishedIntegrationEvent(1)]
public sealed class OrderSubmittedIntegrationEvent : IntegrationEvent
{
    public OrderSubmittedIntegrationEvent(
        Guid id,
        DateTime occurredOnUtc,
        Guid orderId,
        Guid userId,
        Guid customerId,
        Guid? storeId,
        string customerNameSnapshot,
        string storeNameSnapshot,
        string vendorNameSnapshot,
        string customerNationalCodeSnapshot,
        string customerEconomicCodeSnapshot,
        string customerAddressSnapshot,
        string customerPostalCodeSnapshot,
        string storeAddressSnapshot,
        long subtotalMinorUnits,
        long discountMinorUnits,
        long taxMinorUnits,
        long totalMinorUnits,
        string currency,
        Guid? discountReservationId,
        IReadOnlyList<OrderSubmittedLine> lines,
        Guid? paymentMethodId = null,
        bool usesCustomerCredit = false,
        bool usesWallet = false,
        byte inventoryReservationMode = 0)
        : base(id, occurredOnUtc)
    {
        OrderId = orderId;
        UserId = userId;
        CustomerId = customerId;
        StoreId = storeId;
        CustomerNameSnapshot = customerNameSnapshot;
        StoreNameSnapshot = storeNameSnapshot;
        VendorNameSnapshot = vendorNameSnapshot;
        CustomerNationalCodeSnapshot = customerNationalCodeSnapshot;
        CustomerEconomicCodeSnapshot = customerEconomicCodeSnapshot;
        CustomerAddressSnapshot = customerAddressSnapshot;
        CustomerPostalCodeSnapshot = customerPostalCodeSnapshot;
        StoreAddressSnapshot = storeAddressSnapshot;
        SubtotalMinorUnits = subtotalMinorUnits;
        DiscountMinorUnits = discountMinorUnits;
        TaxMinorUnits = taxMinorUnits;
        TotalMinorUnits = totalMinorUnits;
        Currency = currency;
        DiscountReservationId = discountReservationId;
        Lines = lines;
        CorrelationId = orderId;
        PaymentMethodId = paymentMethodId;
        UsesCustomerCredit = usesCustomerCredit;
        UsesWallet = usesWallet;
        InventoryReservationMode = inventoryReservationMode;
    }

    public Guid OrderId { get; init; }

    public Guid CorrelationId { get; init; }
    public Guid UserId { get; init; }
    public Guid CustomerId { get; init; }
    public Guid? StoreId { get; init; }
    public string CustomerNameSnapshot { get; init; }
    public string StoreNameSnapshot { get; init; }
    public string VendorNameSnapshot { get; init; }
    public string CustomerNationalCodeSnapshot { get; init; }
    public string CustomerEconomicCodeSnapshot { get; init; }
    public string CustomerAddressSnapshot { get; init; }
    public string CustomerPostalCodeSnapshot { get; init; }
    public string StoreAddressSnapshot { get; init; }
    public long SubtotalMinorUnits { get; init; }
    public long DiscountMinorUnits { get; init; }
    public long TaxMinorUnits { get; init; }
    public long TotalMinorUnits { get; init; }
    public string Currency { get; init; }
    public Guid? DiscountReservationId { get; init; }
    public IReadOnlyList<OrderSubmittedLine> Lines { get; init; }
    public Guid? PaymentMethodId { get; init; }
    public bool UsesCustomerCredit { get; init; }
    public bool UsesWallet { get; init; }
    public byte InventoryReservationMode { get; init; }
}

public sealed record OrderSubmittedLine(
    Guid OrderLineId,
    Guid ProductId,
    Guid? VendorBranchId,
    int Quantity,
    long UnitPriceMinorUnits,
    long UnitCostMinorUnits,
    string PricingSource,
    string PricingReference,
    string ProductNameSnapshot,
    string ProductSkuSnapshot,
    string UnitSnapshot,
    string VendorNameSnapshot,
    long DiscountMinorUnits,
    decimal TaxPercent,
    long TaxMinorUnits);
