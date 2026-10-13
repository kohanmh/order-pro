using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;

public sealed record CheckoutCartCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CartId,
    Guid PaymentMethodId,
    Guid DeliveryMethodId,
    Guid? VendorId,
    Guid? VendorBranchId,
    string? Notes,
    string CartRowVersion,
    string IdempotencyKey) : ICommand<CheckoutResponse>;
