namespace OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;

public sealed record CheckoutPreviewResponse(
    Guid CartId,
    string CartRowVersion,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long PayableMinorUnits,
    string Currency,
    IReadOnlyList<CheckoutPreviewVendorGroupResponse> VendorGroups,
    IReadOnlyList<CheckoutPreviewLineResponse> Lines);
