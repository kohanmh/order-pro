namespace OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

public sealed record AddProductsToCartCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CustomerId,
    Guid StoreId,
    IReadOnlyList<ProductCartLine> Lines,
    string IdempotencyKey,
    bool AllowPartialStockFailures = false) : ICommand<ReorderResultResponse>;
