using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;

internal enum VolumeGiftOptionAvailability
{
    Available,
    Unavailable,
    InventoryError
}

internal enum VolumeGiftCheckoutAction
{
    None,
    ConfirmGift,
    ConfirmWaiver,
    RequireSelection,
    RequireWaiver,
    SelectionStale,
    InventoryError
}

internal static class VolumeGiftCheckout
{
    public static VolumeGiftOptionAvailability Classify(bool inventoryFailed, bool offerMissing, bool stockShort)
    {
        if (inventoryFailed)
        {
            return VolumeGiftOptionAvailability.InventoryError;
        }

        if (offerMissing || stockShort)
        {
            return VolumeGiftOptionAvailability.Unavailable;
        }

        return VolumeGiftOptionAvailability.Available;
    }

    public static VolumeGiftCheckoutAction Decide(
        CheckoutVolumeReward reward,
        CartVolumeGiftChoice? choice,
        IReadOnlyDictionary<Guid, VolumeGiftOptionAvailability> optionStates)
    {
        if (!string.Equals(reward.RewardKind, "GiftChoice", StringComparison.Ordinal))
        {
            return VolumeGiftCheckoutAction.None;
        }

        if (optionStates.Values.Any(state => state == VolumeGiftOptionAvailability.InventoryError))
        {
            return VolumeGiftCheckoutAction.InventoryError;
        }

        bool selectable = reward.GiftOptions.Any(option =>
            optionStates.GetValueOrDefault(option.OptionId) == VolumeGiftOptionAvailability.Available);
        bool choiceMatchesTier = choice is not null && choice.TierId == reward.TierId;
        if (!choiceMatchesTier)
        {
            return selectable
                ? VolumeGiftCheckoutAction.RequireSelection
                : VolumeGiftCheckoutAction.RequireWaiver;
        }

        if (choice!.Waived)
        {
            return selectable
                ? VolumeGiftCheckoutAction.RequireSelection
                : VolumeGiftCheckoutAction.ConfirmWaiver;
        }

        VolumeGiftOptionAvailability selected = choice.OptionId is Guid optionId
            ? optionStates.GetValueOrDefault(optionId, VolumeGiftOptionAvailability.Unavailable)
            : VolumeGiftOptionAvailability.Unavailable;
        if (selected == VolumeGiftOptionAvailability.Available)
        {
            return VolumeGiftCheckoutAction.ConfirmGift;
        }

        return selectable
            ? VolumeGiftCheckoutAction.SelectionStale
            : VolumeGiftCheckoutAction.RequireWaiver;
    }

    public static int Demand(IReadOnlyList<CartItem> items, Guid productId, int giftQuantity)
    {
        int purchased = items
            .Where(item => item.ProductId == productId)
            .Sum(item => item.Quantity);
        return checked(purchased + giftQuantity);
    }
}
