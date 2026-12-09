using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;

public sealed class CartVolumeGiftChoice : Entity
{
    private CartVolumeGiftChoice()
    {
    }

    private CartVolumeGiftChoice(
        Guid id,
        Guid cartId,
        Guid vendorBranchId,
        Guid discountId,
        Guid tierId,
        Guid? optionId,
        bool waived,
        DateTime chosenAtUtc,
        string? purchaseFingerprint) : base(id)
    {
        CartId = cartId;
        VendorBranchId = vendorBranchId;
        DiscountId = discountId;
        TierId = tierId;
        OptionId = optionId;
        Waived = waived;
        ChosenAtUtc = chosenAtUtc;
        PurchaseFingerprint = purchaseFingerprint;
    }

    public Guid CartId { get; private set; }
    public Guid VendorBranchId { get; private set; }
    public Guid DiscountId { get; private set; }
    public Guid TierId { get; private set; }
    public Guid? OptionId { get; private set; }
    public bool Waived { get; private set; }
    public DateTime ChosenAtUtc { get; private set; }
    public string? PurchaseFingerprint { get; private set; }

    public static Result<CartVolumeGiftChoice> Create(
        Guid cartId,
        Guid vendorBranchId,
        Guid discountId,
        Guid tierId,
        Guid? optionId,
        bool waived,
        DateTime chosenAtUtc,
        string? purchaseFingerprint = null)
    {
        if (cartId == Guid.Empty || vendorBranchId == Guid.Empty || discountId == Guid.Empty || tierId == Guid.Empty)
        {
            return Result.Failure<CartVolumeGiftChoice>(OrderingErrors.VolumeGiftChoiceInvalid);
        }

        if (waived == (optionId.HasValue && optionId.Value != Guid.Empty))
        {
            return Result.Failure<CartVolumeGiftChoice>(OrderingErrors.VolumeGiftChoiceInvalid);
        }

        return new CartVolumeGiftChoice(
            Guid.NewGuid(),
            cartId,
            vendorBranchId,
            discountId,
            tierId,
            waived ? null : optionId,
            waived,
            chosenAtUtc,
            purchaseFingerprint);
    }

    public void Replace(Guid tierId, Guid? optionId, bool waived, DateTime chosenAtUtc, string? purchaseFingerprint)
    {
        TierId = tierId;
        OptionId = waived ? null : optionId;
        Waived = waived;
        ChosenAtUtc = chosenAtUtc;
        PurchaseFingerprint = purchaseFingerprint;
    }
}
