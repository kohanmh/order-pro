using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.SetCartCoupons;

public sealed record SetCartCouponsCommand(
    Guid ActorUserId,
    Guid CartId,
    IReadOnlyList<string> CouponCodes,
    string RowVersion,
    string IdempotencyKey) : ICommand<CartResponse>;
