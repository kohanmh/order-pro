using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;

internal sealed record VolumeGiftStockResult(
    IReadOnlyDictionary<Guid, VolumeGiftOptionAvailability> States,
    IReadOnlyDictionary<(Guid OptionId, Guid ProductId), PricingVerifiedOffer> Offers);

internal static class VolumeGiftStock
{
    public static async Task<VolumeGiftStockResult> EvaluateAsync(
        CheckoutVolumeReward reward,
        IReadOnlyList<CartItem> items,
        Guid? storeId,
        Guid vendorBranchId,
        Guid customerId,
        string bearer,
        IPricingOfferApi pricing,
        IInventoryAvailabilityApi inventory,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<Guid, int>? committedGifts = null,
        Guid pricingUserId = default,
        bool isVisitorSession = false)
    {
        var states = new Dictionary<Guid, VolumeGiftOptionAvailability>();
        var verified = new Dictionary<(Guid OptionId, Guid ProductId), PricingVerifiedOffer>();
        if (storeId is not Guid store || store == Guid.Empty)
        {
            return new VolumeGiftStockResult(states, verified);
        }

        var options = reward.GiftOptions.ToDictionary(option => option.OptionId, option => option.Items
            .GroupBy(item => item.ProductId)
            .Select(product => new PricingProductOfferLine(product.Key,
                VolumeGiftCheckout.Demand(items, product.Key, product.Sum(row => row.Quantity)
                    + (committedGifts?.GetValueOrDefault(product.Key) ?? 0))))
            .ToArray());
        PricingProductOfferLine[] requests = [.. options.Values.SelectMany(lines => lines).Distinct()];
        Result<IReadOnlyDictionary<Guid, decimal>> stock = await inventory.GetAvailableQuantitiesAsync(
            store, vendorBranchId, [.. requests.Select(line => line.ProductId).Distinct()], cancellationToken);
        var offers = new Dictionary<(Guid ProductId, int Quantity), PricingResolvedProductOffer>();
        foreach (PricingProductOfferLine[] batch in requests.Chunk(500))
        {
            Result<IReadOnlyList<PricingResolvedProductOffer>> result = await pricing.ResolveProductOffersAsync(
                customerId, store, batch, bearer, pricingUserId, isVisitorSession, cancellationToken);
            if (result.IsSuccess)
            {
                foreach (PricingResolvedProductOffer offer in result.Value)
                {
                    offers[(offer.ProductId, offer.RequestedQuantity)] = offer;
                }
            }
        }

        foreach ((Guid optionId, PricingProductOfferLine[] lines) in options)
        {
            bool unavailable = lines.Length == 0;
            bool uncertain = false;
            foreach (PricingProductOfferLine line in lines)
            {
                PricingResolvedProductOffer? row = offers.GetValueOrDefault((line.ProductId, line.Quantity));
                PricingVerifiedOffer? offer = row?.Offer;
                bool stockKnown = stock.IsSuccess && stock.Value.ContainsKey(line.ProductId);
                unavailable |= stockKnown && stock.Value[line.ProductId] < line.Quantity
                    || row is not null && (offer is null || offer.VendorBranchId != vendorBranchId);
                uncertain |= !stockKnown || row is null;
                if (offer is not null && offer.VendorBranchId == vendorBranchId)
                {
                    verified[(optionId, line.ProductId)] = offer;
                }
            }

            states[optionId] = VolumeGiftCheckout.Classify(uncertain, unavailable, false);
        }

        return new VolumeGiftStockResult(states, verified);
    }
}
