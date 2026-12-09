namespace OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;

public sealed record CheckoutPreviewResponse(
    Guid CartId,
    string CartRowVersion,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long PayableMinorUnits,
    int SavingsPercent,
    string Currency,
    IReadOnlyList<CheckoutPreviewAppliedDiscountResponse> AppliedDiscounts,
    IReadOnlyList<CheckoutPreviewVendorGroupResponse> VendorGroups,
    IReadOnlyList<CheckoutPreviewLineResponse> Lines,
    IReadOnlyList<CheckoutMethodRef> PaymentMethods,
    IReadOnlyList<CheckoutMethodRef> DeliveryMethods,
    bool QuoteCalculated = true)
{
    public IReadOnlyList<CheckoutPreviewVolumeGiftResponse> VolumeGifts { get; init; } = [];
}
