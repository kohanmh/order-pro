using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.SetCartCoupons;

public sealed record SetCartCouponsCommand(
    Guid ActorUserId,
    Guid CartId,
    IReadOnlyList<string> CouponCodes,
    string RowVersion,
    string IdempotencyKey) : ICommand<CartResponse>;
