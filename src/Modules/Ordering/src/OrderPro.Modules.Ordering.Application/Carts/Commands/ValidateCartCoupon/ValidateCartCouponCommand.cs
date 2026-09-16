using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ValidateCartCoupon;

public sealed record ValidateCartCouponCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CartId,
    string Code,
    string CartRowVersion,
    string IdempotencyKey) : ICommand<CartCouponValidationResponse>;
