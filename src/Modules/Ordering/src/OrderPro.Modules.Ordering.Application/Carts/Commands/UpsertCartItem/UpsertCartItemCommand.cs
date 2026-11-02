using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.UpsertCartItem;

public sealed record UpsertCartItemCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CartId,
    Guid VendorProductId,
    int Quantity,
    string IdempotencyKey,
    string? ExpectedCartRowVersion = null,
    string? MutationSource = null) : ICommand<CartResponse>;
