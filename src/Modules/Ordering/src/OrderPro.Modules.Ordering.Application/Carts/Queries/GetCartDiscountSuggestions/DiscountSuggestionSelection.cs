namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

/// <summary>
/// Pure ranking / carton-tier selection for discount suggestions.
/// Keeps dependency-free decisions out of the Orchestrator I/O path.
/// </summary>
internal static class DiscountSuggestionSelection
{
    public const int DefaultMaxSuggestions = 10;

    public static IReadOnlyDictionary<(Guid DiscountId, Guid VendorBranchId), decimal>
        NearestPurchasableCartonShares(
            IEnumerable<(Guid? CartonDiscountId, Guid VendorBranchId, decimal? TargetCartonShare)> purchasable) =>
        purchasable
            .Where(item => item.CartonDiscountId.HasValue && item.TargetCartonShare is decimal)
            .GroupBy(item => (item.CartonDiscountId!.Value, item.VendorBranchId))
            .ToDictionary(
                group => group.Key,
                group => group.Min(item => item.TargetCartonShare!.Value));

    public static bool IsNearestPurchasableCartonTier(
        Guid? cartonDiscountId,
        Guid vendorBranchId,
        decimal? targetCartonShare,
        IReadOnlyDictionary<(Guid DiscountId, Guid VendorBranchId), decimal> nearestByDiscountBranch)
    {
        if (cartonDiscountId is not Guid discountId || targetCartonShare is not decimal share)
        {
            return true;
        }

        return nearestByDiscountBranch[(discountId, vendorBranchId)] == share;
    }

    public static IReadOnlyList<T> CapPerVendorBranch<T>(
        IEnumerable<T> ranked,
        Func<T, Guid> vendorBranchId,
        int maxPerVendorBranch,
        out int rejectedByCap)
    {
        var available = new List<T>();
        var counts = new Dictionary<Guid, int>();
        rejectedByCap = 0;
        foreach (T item in ranked)
        {
            Guid branchId = vendorBranchId(item);
            counts.TryGetValue(branchId, out int count);
            if (count >= maxPerVendorBranch)
            {
                rejectedByCap++;
                continue;
            }

            available.Add(item);
            counts[branchId] = count + 1;
        }

        return available;
    }

    /// <summary>
    /// Next-tier first, then independent; total unique capped at <paramref name="maxTotal"/>.
    /// Within next-tier, best option per plan (ReasonDiscountId / carton id) is kept first.
    /// </summary>
    public static IReadOnlyList<T> TakeNextTierThenIndependent<T>(
        IEnumerable<T> ranked,
        Func<T, string> suggestionKind,
        Func<T, Guid?> planId,
        Func<T, long> additionalPurchaseGross,
        Func<T, long> incrementalSavingsGross,
        Func<T, int> addedUnits,
        Func<T, Guid> stableKey,
        int maxTotal,
        out int rejectedByCap)
    {
        T[] nextTier =
        [
            .. ranked
                .Where(item => suggestionKind(item) == CartDiscountSuggestionKinds.NextTier)
                .GroupBy(item => planId(item) ?? stableKey(item))
                .Select(group => group
                    .OrderBy(item => additionalPurchaseGross(item))
                    .ThenByDescending(item => incrementalSavingsGross(item))
                    .ThenBy(item => addedUnits(item))
                    .ThenBy(item => stableKey(item))
                    .First())
                .OrderBy(item => additionalPurchaseGross(item))
                .ThenByDescending(item => incrementalSavingsGross(item))
                .ThenBy(item => addedUnits(item))
                .ThenBy(item => stableKey(item))
        ];

        T[] independent =
        [
            .. ranked
                .Where(item => suggestionKind(item) != CartDiscountSuggestionKinds.NextTier)
                .OrderBy(item => additionalPurchaseGross(item))
                .ThenByDescending(item => incrementalSavingsGross(item))
                .ThenBy(item => addedUnits(item))
                .ThenBy(item => stableKey(item))
        ];

        T[] ordered = [.. nextTier, .. independent];
        if (ordered.Length <= maxTotal)
        {
            rejectedByCap = 0;
            return ordered;
        }

        rejectedByCap = ordered.Length - maxTotal;
        return ordered.Take(maxTotal).ToArray();
    }
}
