using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;

internal static class VolumeGiftStock
{
    public static async Task<Result<IReadOnlyDictionary<Guid, VolumeGiftOptionAvailability>>> EvaluateAsync(
        CheckoutVolumeReward reward,
        IReadOnlyList<CartItem> items,
        Guid? storeId,
        Guid vendorBranchId,
        Guid customerId,
        string bearer,
        IPricingApi pricing,
        IInventoryApi inventory,
        CancellationToken cancellationToken)
    {
        if (storeId is not Guid store || store == Guid.Empty)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, VolumeGiftOptionAvailability>>(
                OrderingErrors.VolumeGiftInventoryFailed);
        }

        var states = new Dictionary<Guid, VolumeGiftOptionAvailability>();
        foreach (CheckoutVolumeGiftOption option in reward.GiftOptions)
        {
            states[option.OptionId] = await ClassifyOptionAsync(
                option,
                items,
                store,
                vendorBranchId,
                customerId,
                bearer,
                pricing,
                inventory,
                cancellationToken);
        }

        return states;
    }

    private static async Task<VolumeGiftOptionAvailability> ClassifyOptionAsync(
        CheckoutVolumeGiftOption option,
        IReadOnlyList<CartItem> items,
        Guid storeId,
        Guid vendorBranchId,
        Guid customerId,
        string bearer,
        IPricingApi pricing,
        IInventoryApi inventory,
        CancellationToken cancellationToken)
    {
        VolumeGiftOptionAvailability state = VolumeGiftOptionAvailability.Available;
        foreach (IGrouping<Guid, CheckoutVolumeGiftItem> product in option.Items.GroupBy(item => item.ProductId))
        {
            int giftQuantity = product.Sum(item => item.Quantity);
            int demand = VolumeGiftCheckout.Demand(items, product.Key, giftQuantity);
            Result<decimal> stock = await inventory.GetAvailableQuantityAsync(
                product.Key,
                storeId,
                vendorBranchId,
                cancellationToken);
            if (stock.IsFailure)
            {
                return VolumeGiftOptionAvailability.InventoryError;
            }

            Result<IReadOnlyList<PricingResolvedProductOffer>> offers = await pricing.ResolveProductOffersAsync(
                customerId,
                storeId,
                [new PricingProductOfferLine(product.Key, demand)],
                bearer,
                cancellationToken);
            if (offers.IsFailure)
            {
                return VolumeGiftOptionAvailability.InventoryError;
            }

            PricingResolvedProductOffer? resolved = offers.Value.FirstOrDefault(offer => offer.ProductId == product.Key);
            bool offerMissing = resolved?.Offer is null
                || resolved.Offer.VendorBranchId != vendorBranchId;
            bool stockShort = stock.Value < demand;
            VolumeGiftOptionAvailability itemState = VolumeGiftCheckout.Classify(false, offerMissing, stockShort);
            if (itemState == VolumeGiftOptionAvailability.Unavailable)
            {
                state = VolumeGiftOptionAvailability.Unavailable;
            }
        }

        return option.Items.Count == 0
            ? VolumeGiftOptionAvailability.Unavailable
            : state;
    }
}
