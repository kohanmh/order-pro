using MassTransit;

namespace OrderPro.Modules.Ordering.Presentation.Sagas.PlaceOrder;

public sealed class PlaceOrderSagaState
    : SagaStateMachineInstance,
      ISagaVersion
{
    public Guid CorrelationId { get; set; }
    public int Version { get; set; }
    public string CurrentState { get; set; } = default!;
    public Guid OrderId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid UserId { get; set; }
    public string Currency { get; set; } = "IRR";
    public long TotalMinorUnits { get; set; }
    public string CustomerNameSnapshot { get; set; } = string.Empty;
    public string StoreNameSnapshot { get; set; } = string.Empty;
    public string VendorNameSnapshot { get; set; } = string.Empty;
    public string CustomerNationalCodeSnapshot { get; set; } = string.Empty;
    public string CustomerEconomicCodeSnapshot { get; set; } = string.Empty;
    public string CustomerAddressSnapshot { get; set; } = string.Empty;
    public string CustomerPostalCodeSnapshot { get; set; } = string.Empty;
    public string StoreAddressSnapshot { get; set; } = string.Empty;
    public bool InventoryReserved { get; set; }
    public byte InventoryReservationMode { get; set; }
    public bool InvoiceIssued { get; set; }
    public List<PlaceOrderSagaLine> Lines { get; set; } = [];
}

public sealed class PlaceOrderSagaLine
{
    public Guid OrderLineId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? VendorBranchId { get; set; }
    public int Quantity { get; set; }
    public long UnitPriceMinorUnits { get; set; }
    public long DiscountMinorUnits { get; set; }
    public decimal TaxPercent { get; set; }
    public long TaxMinorUnits { get; set; }
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string ProductSkuSnapshot { get; set; } = string.Empty;
    public string UnitSnapshot { get; set; } = string.Empty;
    public string VendorNameSnapshot { get; set; } = string.Empty;
    public long UnitCostMinorUnits { get; set; }
    public string PricingSource { get; set; } = string.Empty;
    public string PricingReference { get; set; } = string.Empty;
}
