using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.RepriceCart;

public sealed record RepriceCartCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CartId,
    Guid? VendorBranchId,
    string IdempotencyKey) : ICommand<CartResponse>;
