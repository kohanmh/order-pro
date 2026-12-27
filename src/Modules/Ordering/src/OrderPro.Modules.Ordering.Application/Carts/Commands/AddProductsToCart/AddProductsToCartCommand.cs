namespace OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

public sealed record AddProductsToCartCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CustomerId,
    Guid StoreId,
    IReadOnlyList<ProductCartLine> Lines,
    string IdempotencyKey,
    bool AllowPartialStockFailures = false,
    Guid PricingUserId = default,
    bool IsVisitorSession = false,
    bool RequireAllLines = false,
    string? ExpectedCartRowVersion = null,
    string IdempotencyOperation = "add_products_to_cart",
    Guid? SuggestionCartId = null,
    Guid? SuggestionId = null,
    Guid? SuggestionVendorBranchId = null) : ICommand<ReorderResultResponse>;
