namespace OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

public sealed record ReorderLineResponse(
    Guid ProductId,
    int Quantity);
