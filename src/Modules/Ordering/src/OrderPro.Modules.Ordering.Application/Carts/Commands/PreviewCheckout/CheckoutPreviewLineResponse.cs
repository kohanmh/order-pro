namespace OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;

public sealed record CheckoutPreviewLineResponse(
    Guid CartItemId,
    Guid ProductId,
    Guid VendorId,
    Guid VendorBranchId,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long TotalMinorUnits);
