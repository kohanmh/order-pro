
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;

public sealed record CheckoutResponse(Guid OrderId, string Status)
{
    public static CheckoutResponse Submitted(Guid orderId) =>
        new(orderId, OrderingStatusDisplay.Checkout("Submitted"));

    public static CheckoutResponse PendingReservation(Guid orderId) =>
        new(orderId, OrderingStatusDisplay.Checkout("PendingReservation"));
}
