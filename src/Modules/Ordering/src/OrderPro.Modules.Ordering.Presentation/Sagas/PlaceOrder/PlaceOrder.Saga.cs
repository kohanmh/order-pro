using MassTransit;

namespace OrderPro.Modules.Ordering.Presentation.Sagas.PlaceOrder;

public sealed class PlaceOrderSaga : MassTransitStateMachine<PlaceOrderSagaState>
{
    public State ReservingInventory { get; private set; } = default!;
    public State ReleasingInventory { get; private set; } = default!;
    //add other state
}