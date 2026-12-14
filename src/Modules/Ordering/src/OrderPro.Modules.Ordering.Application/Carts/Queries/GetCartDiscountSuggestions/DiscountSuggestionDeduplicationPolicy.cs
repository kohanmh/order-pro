namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal static class DiscountSuggestionDeduplicationPolicy
{
    internal static string Key(IEnumerable<DiscountSuggestionTargetIdentity> targets) =>
        string.Join(
            "|",
            targets
                .Where(target => target.TargetQuantity != target.CurrentQuantity)
                .OrderBy(target => target.VendorProductId)
                .ThenBy(target => target.TargetQuantity)
                .Select(target => $"{target.VendorProductId:N}:{target.TargetQuantity}"));
}
