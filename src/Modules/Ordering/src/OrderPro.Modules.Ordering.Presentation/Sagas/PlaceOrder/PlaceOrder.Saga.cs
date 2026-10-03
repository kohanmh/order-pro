using MassTransit;

namespace OrderPro.Modules.Ordering.Presentation.Sagas.PlaceOrder;

public sealed class PlaceOrderSaga
    : MassTransitStateMachine<PlaceOrderSagaState>
{
    public State InventoryReservationPending { get; private set; } = default!;
    public State PaymentPending { get; private set; } = default!;
    public State InventoryReleasePending { get; private set; } = default!;
    public State OrderCompletionPending { get; private set; } = default!;


}