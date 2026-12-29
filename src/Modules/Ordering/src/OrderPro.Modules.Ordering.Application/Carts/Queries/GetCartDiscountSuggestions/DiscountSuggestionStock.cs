using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal enum DiscountSuggestionStockOutcome
{
    Available,
    Insufficient,
    LookupFailed
}

/// <summary>
/// Classifies cart lines and validates proposed quantities against a cached
/// branch-scoped inventory lookup. Unrelated blocked lines never consume stock
/// for an independent suggestion.
/// </summary>
internal static class DiscountSuggestionStock
{
    public static string ClassifyCartLine(
        CurrentCartItem item,
        bool permitted,
        InventoryAvailabilityLookup stock)
    {
        if (item.VendorBranchId is not Guid branchId || branchId == Guid.Empty)
        {
            return CartDiscountSuggestionBlockedReasons.InvalidVendorBranch;
        }

        if (!permitted)
        {
            return CartDiscountSuggestionBlockedReasons.ProductNotAllowed;
        }

        var key = new InventoryAvailabilityKey(item.ProductId, branchId);
        if (stock.FailedKeys.Contains(key))
        {
            return CartDiscountSuggestionBlockedReasons.InventoryUnavailable;
        }

        if (!stock.Quantities.TryGetValue(key, out decimal available))
        {
            return CartDiscountSuggestionBlockedReasons.InventoryUnavailable;
        }

        if (available <= 0)
        {
            return CartDiscountSuggestionBlockedReasons.OutOfStock;
        }

        if (available < item.Quantity)
        {
            return CartDiscountSuggestionBlockedReasons.InsufficientStock;
        }

        return CartDiscountSuggestionBlockedReasons.Eligible;
    }

    public static bool IsEligible(string status) =>
        string.Equals(status, CartDiscountSuggestionBlockedReasons.Eligible, StringComparison.Ordinal);

    public static IEnumerable<InventoryAvailabilityKey> CollectKeys(
        IEnumerable<CurrentCartItem> cartItems,
        IEnumerable<Candidate> candidates)
    {
        foreach (CurrentCartItem item in cartItems)
        {
            if (item.VendorBranchId is Guid branchId && branchId != Guid.Empty && item.ProductId != Guid.Empty)
            {
                yield return new InventoryAvailabilityKey(item.ProductId, branchId);
            }
        }

        foreach (Candidate candidate in candidates)
        {
            if (candidate.Offer.ProductId != Guid.Empty && candidate.Offer.VendorBranchId != Guid.Empty)
            {
                yield return new InventoryAvailabilityKey(
                    candidate.Offer.ProductId,
                    candidate.Offer.VendorBranchId);
            }
        }
    }

    public static IEnumerable<InventoryAvailabilityKey> RequiredKeys(
        CandidateSaving item,
        IReadOnlyList<Candidate> eligibleCurrentCandidates)
    {
        var seen = new HashSet<InventoryAvailabilityKey>();
        foreach (CandidateTarget target in item.Targets)
        {
            var key = new InventoryAvailabilityKey(target.Offer.ProductId, target.Offer.VendorBranchId);
            if (seen.Add(key))
            {
                yield return key;
            }
        }

        var targetItemIds = item.Targets.Select(target => target.Candidate.ItemId).ToHashSet();
        foreach (Candidate other in eligibleCurrentCandidates.Where(candidate => !targetItemIds.Contains(candidate.ItemId)))
        {
            var key = new InventoryAvailabilityKey(other.Offer.ProductId, other.Offer.VendorBranchId);
            if (seen.Add(key))
            {
                yield return key;
            }
        }
    }

    public static DiscountSuggestionStockOutcome Evaluate(
        CandidateSaving item,
        IReadOnlyList<Candidate> eligibleCurrentCandidates,
        InventoryAvailabilityLookup stock)
    {
        var requiredByKey = new Dictionary<InventoryAvailabilityKey, long>();

        void AddRequired(InventoryAvailabilityKey key, long quantity) =>
            requiredByKey[key] = requiredByKey.GetValueOrDefault(key) + quantity;

        foreach (CandidateTarget target in item.Targets)
        {
            AddRequired(
                new InventoryAvailabilityKey(target.Offer.ProductId, target.Offer.VendorBranchId),
                target.TargetQuantity);
        }

        var targetItemIds = item.Targets.Select(target => target.Candidate.ItemId).ToHashSet();
        foreach (Candidate other in eligibleCurrentCandidates.Where(candidate => !targetItemIds.Contains(candidate.ItemId)))
        {
            AddRequired(
                new InventoryAvailabilityKey(other.Offer.ProductId, other.Offer.VendorBranchId),
                other.CurrentQuantity);
        }

        foreach ((InventoryAvailabilityKey key, long required) in requiredByKey)
        {
            if (stock.FailedKeys.Contains(key) || !stock.Quantities.TryGetValue(key, out decimal available))
            {
                return DiscountSuggestionStockOutcome.LookupFailed;
            }

            if (available < required)
            {
                return DiscountSuggestionStockOutcome.Insufficient;
            }
        }

        return DiscountSuggestionStockOutcome.Available;
    }

    public static bool TargetIsReachable(
        CandidateTargetPlan plan,
        InventoryAvailabilityLookup stock)
    {
        var key = new InventoryAvailabilityKey(
            plan.Candidate.Offer.ProductId,
            plan.Candidate.Offer.VendorBranchId);
        if (stock.FailedKeys.Contains(key) || !stock.Quantities.TryGetValue(key, out decimal available))
        {
            // Lookup failure is not zero stock; keep the target so the later
            // evaluation can reject it as InventoryUnavailable.
            return true;
        }

        return available >= plan.TargetQuantity;
    }
}
