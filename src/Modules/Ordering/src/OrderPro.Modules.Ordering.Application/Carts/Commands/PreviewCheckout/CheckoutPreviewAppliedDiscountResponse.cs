

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;

public sealed record CheckoutPreviewAppliedDiscountResponse(
    Guid DiscountId,
    string Name,
    string Code,
    long AmountMinorUnits);
