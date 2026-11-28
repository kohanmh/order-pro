

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;

public sealed record CheckoutPreviewVendorGroupResponse(
    Guid VendorId,
    Guid VendorBranchId,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long TotalMinorUnits,
    int SavingsPercent,
    IReadOnlyList<string> AppliedDiscountNames);
