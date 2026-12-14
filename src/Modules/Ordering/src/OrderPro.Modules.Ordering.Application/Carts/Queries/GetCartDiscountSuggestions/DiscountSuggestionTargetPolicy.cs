namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal static class DiscountSuggestionTargetPolicy
{
    internal static int Resolve(
        bool isExisting,
        int currentQuantity,
        int initialQuantity,
        int suggestedQuantity,
        int packSize,
        int maxOrderQuantity)
    {
        if (isExisting && suggestedQuantity <= currentQuantity)
        {
            return currentQuantity;
        }

        int fallback = isExisting ? currentQuantity : initialQuantity;
        int requested = Math.Max(fallback, suggestedQuantity);
        Result<int> rounded = CartPricing.RoundToPack(requested, packSize);
        int target = rounded.IsSuccess ? rounded.Value : fallback;
        if (maxOrderQuantity > 0 && target > maxOrderQuantity)
        {
            return currentQuantity;
        }

        return target;
    }
}
