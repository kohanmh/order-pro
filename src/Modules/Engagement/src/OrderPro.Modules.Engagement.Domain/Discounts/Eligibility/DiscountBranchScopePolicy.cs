namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class DiscountBranchScopePolicy
{
    public static DiscountLine[] ForCandidate(IReadOnlyList<DiscountLine> lines, DiscountCandidate candidate) =>
        candidate.VendorIds.Count == 0
            ? lines.ToArray()
            : lines.Where(line => line.VendorId.HasValue && candidate.VendorIds.Contains(line.VendorId.Value)).ToArray();
}
