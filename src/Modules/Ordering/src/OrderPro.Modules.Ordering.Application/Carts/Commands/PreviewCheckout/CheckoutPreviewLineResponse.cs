

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;

public sealed record CheckoutPreviewLineResponse(
    Guid CartItemId,
    Guid ProductId,
    Guid VendorId,
    Guid VendorBranchId,
    int Quantity,
    long UnitPriceMinorUnits,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long TotalMinorUnits,
    int SavingsPercent,
    IReadOnlyList<string> AppliedDiscountNames);
