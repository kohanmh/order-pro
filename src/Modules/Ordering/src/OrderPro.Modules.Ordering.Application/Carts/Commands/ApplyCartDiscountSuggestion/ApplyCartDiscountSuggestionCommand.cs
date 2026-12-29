using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ApplyCartDiscountSuggestion;

public sealed record ApplyCartDiscountSuggestionCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CartId,
    Guid SuggestionId,
    Guid VendorBranchId,
    string ExpectedCartRowVersion,
    string IdempotencyKey,
    Guid PricingUserId = default,
    bool IsVisitorSession = false) : ICommand<CartResponse>;
