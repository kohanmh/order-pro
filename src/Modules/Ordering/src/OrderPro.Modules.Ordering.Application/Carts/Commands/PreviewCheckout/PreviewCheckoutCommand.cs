namespace OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;

public sealed record PreviewCheckoutCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CartId,
    Guid? VendorId,
    Guid? VendorBranchId,
    Guid? PaymentMethodId,
    Guid? DeliveryMethodId,
    bool MethodsOnly = false,
    Guid PricingUserId = default,
    bool IsVisitorSession = false) : ICommand<CheckoutPreviewResponse>;