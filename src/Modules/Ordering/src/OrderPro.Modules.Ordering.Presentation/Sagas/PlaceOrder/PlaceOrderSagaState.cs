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
    public decimal TotalAmount { get; set; }
    public bool InventoryReserved { get; set; }
    public bool PaymentCompleted { get; set; }
}