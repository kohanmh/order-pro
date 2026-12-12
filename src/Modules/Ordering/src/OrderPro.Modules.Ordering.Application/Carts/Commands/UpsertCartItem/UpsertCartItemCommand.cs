using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.UpsertCartItem;

public sealed record UpsertCartItemCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CartId,
    Guid VendorProductId,
    int Quantity,
    string IdempotencyKey,
    string? ExpectedCartRowVersion = null,
    string? MutationSource = null,
    Guid PricingUserId = default,
    bool IsVisitorSession = false) : ICommand<CartResponse>;
