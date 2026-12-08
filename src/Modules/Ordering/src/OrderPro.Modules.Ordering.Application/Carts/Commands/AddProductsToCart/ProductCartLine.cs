namespace OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

public sealed record ProductCartLine(
    Guid ProductId,
    int Quantity);