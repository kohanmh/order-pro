using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Domain.Carts;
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
    public static string Fingerprint(Cart cart, CheckoutContext context, CheckoutVolumeReward reward, Guid? paymentMethodId) =>
        IdempotencyFingerprint.Compute(new
        {
            cart.CustomerId,
            cart.StoreId,
            Coupons = cart.CouponCodes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Order(StringComparer.Ordinal).ToArray(),
            PaymentMethodId = paymentMethodId,
            CustomerCategories = context.Audience.CustomerCategoryIds.Order().ToArray(),
            StoreCategories = context.Audience.StoreCategoryIds.Order().ToArray(),
            Offers = context.Items.OrderBy(item => item.Id).Select(item => new { item.Id, item.VendorProductId }).ToArray(),
            Lines = context.QuoteLines.OrderBy(line => line.ItemId).Select(
                line => line with { CategoryIds = [.. line.CategoryIds.Order()] }).ToArray(),
            reward.DiscountId,
            reward.TierId,
            Options = reward.GiftOptions.OrderBy(option => option.OptionId).ToArray()
        });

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
        IReadOnlyDictionary<Guid, VolumeGiftOptionAvailability> optionStates,
        string? purchaseFingerprint = null)
    {
        if (!string.Equals(reward.RewardKind, "GiftChoice", StringComparison.Ordinal))
        {
            return VolumeGiftCheckoutAction.None;
        }

        bool selectable = reward.GiftOptions.Any(option =>
            optionStates.GetValueOrDefault(option.OptionId, VolumeGiftOptionAvailability.InventoryError) == VolumeGiftOptionAvailability.Available);
        bool uncertain = reward.GiftOptions.Count == 0 || reward.GiftOptions.Any(option =>
            optionStates.GetValueOrDefault(option.OptionId, VolumeGiftOptionAvailability.InventoryError) == VolumeGiftOptionAvailability.InventoryError);
        bool choiceMatchesTier = choice is not null && choice.TierId == reward.TierId
            && string.Equals(purchaseFingerprint, choice.PurchaseFingerprint, StringComparison.Ordinal);
        VolumeGiftCheckoutAction noSelectable = uncertain
            ? VolumeGiftCheckoutAction.InventoryError
            : VolumeGiftCheckoutAction.RequireWaiver;
        if (!choiceMatchesTier)
        {
            if (!selectable)
            {
                return noSelectable;
            }

            return choice is null || choice.TierId != reward.TierId
                ? VolumeGiftCheckoutAction.RequireSelection
                : VolumeGiftCheckoutAction.SelectionStale;
        }

        if (choice!.Waived)
        {
            if (selectable)
            {
                return VolumeGiftCheckoutAction.RequireSelection;
            }

            return uncertain ? VolumeGiftCheckoutAction.InventoryError : VolumeGiftCheckoutAction.ConfirmWaiver;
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
            : noSelectable;
    }

    public static int Demand(IReadOnlyList<CartItem> items, Guid productId, int giftQuantity)
    {
        int purchased = items
            .Where(item => item.ProductId == productId)
            .Sum(item => item.Quantity);
        return checked(purchased + giftQuantity);
    }

    public static void AddDemand(Dictionary<Guid, int> demand, CheckoutVolumeGiftOption option)
    {
        foreach (CheckoutVolumeGiftItem item in option.Items)
        {
            demand[item.ProductId] = checked(demand.GetValueOrDefault(item.ProductId) + item.Quantity);
        }
    }
}
