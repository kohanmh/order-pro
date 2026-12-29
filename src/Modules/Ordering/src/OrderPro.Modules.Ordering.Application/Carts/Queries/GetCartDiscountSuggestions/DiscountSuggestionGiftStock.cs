using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

/// <summary>
/// Gift-tier availability for a quoted suggestion. A newly unlocked gift tier
/// stays only when at least one option can be fulfilled from the same branch
/// after adding gift demand to the proposed cart quantity. The engine is not
/// asked to fall back to a lower tier.
/// </summary>
internal static class DiscountSuggestionGiftStock
{
    public static IEnumerable<InventoryAvailabilityKey> CollectKeys(
        CheckoutDiscountQuote proposed,
        CheckoutDiscountQuote baseline,
        Guid vendorBranchId)
    {
        foreach (CheckoutVolumeReward reward in NewlyUnlockedGifts(proposed, baseline))
        {
            foreach (CheckoutVolumeGiftItem item in reward.GiftOptions.SelectMany(option => option.Items))
            {
                if (item.ProductId != Guid.Empty && vendorBranchId != Guid.Empty)
                {
                    yield return new InventoryAvailabilityKey(item.ProductId, vendorBranchId);
                }
            }
        }
    }

    public static DiscountSuggestionStockOutcome IsSelectable(
        CheckoutDiscountQuote proposed,
        CheckoutDiscountQuote baseline,
        CandidateSaving suggestion,
        IReadOnlyList<Candidate> eligibleCurrentCandidates,
        InventoryAvailabilityLookup stock)
    {
        CheckoutVolumeReward[] rewards = [.. NewlyUnlockedGifts(proposed, baseline)];
        if (rewards.Length == 0)
        {
            return DiscountSuggestionStockOutcome.Available;
        }

        Guid branchId = suggestion.Target.Offer.VendorBranchId;
        bool anyLookupFailed = false;
        foreach (CheckoutVolumeReward reward in rewards)
        {
            DiscountSuggestionStockOutcome rewardOutcome = EvaluateReward(
                reward,
                suggestion,
                eligibleCurrentCandidates,
                branchId,
                stock);
            if (rewardOutcome == DiscountSuggestionStockOutcome.Available)
            {
                continue;
            }

            if (rewardOutcome == DiscountSuggestionStockOutcome.LookupFailed)
            {
                anyLookupFailed = true;
                continue;
            }

            return DiscountSuggestionStockOutcome.Insufficient;
        }

        return anyLookupFailed
            ? DiscountSuggestionStockOutcome.LookupFailed
            : DiscountSuggestionStockOutcome.Available;
    }

    private static DiscountSuggestionStockOutcome EvaluateReward(
        CheckoutVolumeReward reward,
        CandidateSaving suggestion,
        IReadOnlyList<Candidate> eligibleCurrentCandidates,
        Guid branchId,
        InventoryAvailabilityLookup stock)
    {
        if (reward.GiftOptions.Count == 0)
        {
            return DiscountSuggestionStockOutcome.Insufficient;
        }

        bool anyAvailable = false;
        bool anyLookupFailed = false;
        foreach (CheckoutVolumeGiftOption option in reward.GiftOptions)
        {
            DiscountSuggestionStockOutcome optionOutcome = EvaluateOption(
                option,
                suggestion,
                eligibleCurrentCandidates,
                branchId,
                stock);
            if (optionOutcome == DiscountSuggestionStockOutcome.Available)
            {
                anyAvailable = true;
            }
            else if (optionOutcome == DiscountSuggestionStockOutcome.LookupFailed)
            {
                anyLookupFailed = true;
            }
        }

        if (anyAvailable)
        {
            return DiscountSuggestionStockOutcome.Available;
        }

        return anyLookupFailed
            ? DiscountSuggestionStockOutcome.LookupFailed
            : DiscountSuggestionStockOutcome.Insufficient;
    }

    private static DiscountSuggestionStockOutcome EvaluateOption(
        CheckoutVolumeGiftOption option,
        CandidateSaving suggestion,
        IReadOnlyList<Candidate> eligibleCurrentCandidates,
        Guid branchId,
        InventoryAvailabilityLookup stock)
    {
        if (option.Items.Count == 0)
        {
            return DiscountSuggestionStockOutcome.Insufficient;
        }

        foreach (IGrouping<Guid, CheckoutVolumeGiftItem> product in option.Items.GroupBy(item => item.ProductId))
        {
            var key = new InventoryAvailabilityKey(product.Key, branchId);
            if (stock.FailedKeys.Contains(key) || !stock.Quantities.TryGetValue(key, out decimal available))
            {
                return DiscountSuggestionStockOutcome.LookupFailed;
            }

            int giftQuantity = product.Sum(item => item.Quantity);
            int purchased = ProposedQuantity(product.Key, suggestion, eligibleCurrentCandidates);
            if (available < purchased + giftQuantity)
            {
                return DiscountSuggestionStockOutcome.Insufficient;
            }
        }

        return DiscountSuggestionStockOutcome.Available;
    }

    private static int ProposedQuantity(
        Guid productId,
        CandidateSaving suggestion,
        IReadOnlyList<Candidate> eligibleCurrentCandidates)
    {
        int quantity = 0;
        var replaced = suggestion.Targets.Select(target => target.Candidate.ItemId).ToHashSet();
        foreach (Candidate candidate in eligibleCurrentCandidates.Where(item =>
                     item.Offer.ProductId == productId && !replaced.Contains(item.ItemId)))
        {
            quantity += candidate.CurrentQuantity;
        }

        foreach (CandidateTarget target in suggestion.Targets.Where(item => item.Offer.ProductId == productId))
        {
            quantity += target.TargetQuantity;
        }

        return quantity;
    }

    private static IEnumerable<CheckoutVolumeReward> NewlyUnlockedGifts(
        CheckoutDiscountQuote proposed,
        CheckoutDiscountQuote baseline)
    {
        var baselineKeys = baseline.VolumeRewards
            .Where(reward => string.Equals(reward.RewardKind, "GiftChoice", StringComparison.Ordinal))
            .Select(reward => (reward.DiscountId, reward.TierId))
            .ToHashSet();
        return proposed.VolumeRewards.Where(reward =>
            string.Equals(reward.RewardKind, "GiftChoice", StringComparison.Ordinal)
            && !baselineKeys.Contains((reward.DiscountId, reward.TierId)));
    }
}