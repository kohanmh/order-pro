namespace OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

public sealed record SkippedReorderLineResponse(
    Guid ProductId,
    string ReasonCode);