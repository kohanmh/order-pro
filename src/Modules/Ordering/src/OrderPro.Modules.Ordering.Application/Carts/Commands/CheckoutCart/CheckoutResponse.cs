namespace OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;

public sealed record CheckoutResponse(Guid OrderId, string Status = "Submitted");
