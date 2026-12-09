namespace OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;

public sealed record CheckoutPreviewVolumeGiftResponse(
    Guid DiscountId,
    string Name,
    Guid TierId,
    decimal? TierMinimum,
    string Basis,
    Guid VendorBranchId,
    string Status,
    Guid? SelectedOptionId,
    IReadOnlyList<CheckoutPreviewVolumeGiftOption> Options);

public sealed record CheckoutPreviewVolumeGiftOption(
    Guid OptionId,
    string Availability,
    IReadOnlyList<CheckoutPreviewVolumeGiftItem> Items);

public sealed record CheckoutPreviewVolumeGiftItem(Guid ProductId, string Name, int Quantity, string Unit);
