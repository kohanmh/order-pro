namespace OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;

public sealed record CheckoutCartCommand(
    Guid ActorUserId,
    Guid OrderUserId,
    Guid? VisitId,
    string BearerToken,
    Guid CartId,
    Guid PaymentMethodId,
    Guid DeliveryMethodId,
    Guid? VendorId,
    Guid? VendorBranchId,
    string? Notes,
    string CartRowVersion,
    string IdempotencyKey,
    Guid PricingUserId = default,
    bool IsVisitorSession = false) : ICommand<CheckoutResponse>;
