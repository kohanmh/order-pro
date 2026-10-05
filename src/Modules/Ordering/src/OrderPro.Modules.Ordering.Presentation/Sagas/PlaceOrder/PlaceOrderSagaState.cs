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
    public bool InventoryReserved { get; set; }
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
}
