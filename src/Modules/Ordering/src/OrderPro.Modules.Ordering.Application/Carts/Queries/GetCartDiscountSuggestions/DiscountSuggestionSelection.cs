namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

/// <summary>
/// Pure ranking / carton-tier selection for discount suggestions.
/// Keeps dependency-free decisions out of the Orchestrator I/O path.
/// </summary>
internal static class DiscountSuggestionSelection
{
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
}
