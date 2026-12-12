using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class DiscountSuggestionSelectionTests
{
    [Fact]
    public void Nearest_purchasable_carton_keeps_closer_tier_when_both_in_stock()
    {
        var discountId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        (Guid? CartonDiscountId, Guid VendorBranchId, decimal? TargetCartonShare)[] purchasable =
        [
            (discountId, branchId, 12m),
            (discountId, branchId, 24m)
        ];

        IReadOnlyDictionary<(Guid DiscountId, Guid VendorBranchId), decimal> nearest =
            DiscountSuggestionSelection.NearestPurchasableCartonShares(purchasable);

        Assert.Equal(12m, nearest[(discountId, branchId)]);
        Assert.True(DiscountSuggestionSelection.IsNearestPurchasableCartonTier(
            discountId, branchId, 12m, nearest));
        Assert.False(DiscountSuggestionSelection.IsNearestPurchasableCartonTier(
            discountId, branchId, 24m, nearest));
    }

    [Fact]
    public void When_nearer_tier_missing_from_purchasable_farther_tier_is_selected()
    {
        var discountId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        (Guid? CartonDiscountId, Guid VendorBranchId, decimal? TargetCartonShare)[] purchasable =
        [
            (discountId, branchId, 24m)
        ];

        IReadOnlyDictionary<(Guid DiscountId, Guid VendorBranchId), decimal> nearest =
            DiscountSuggestionSelection.NearestPurchasableCartonShares(purchasable);

        Assert.Equal(24m, nearest[(discountId, branchId)]);
        Assert.True(DiscountSuggestionSelection.IsNearestPurchasableCartonTier(
            discountId, branchId, 24m, nearest));
    }

    [Fact]
    public void Non_carton_options_are_always_nearest()
    {
        IReadOnlyDictionary<(Guid DiscountId, Guid VendorBranchId), decimal> nearest =
            DiscountSuggestionSelection.NearestPurchasableCartonShares([]);

        Assert.True(DiscountSuggestionSelection.IsNearestPurchasableCartonTier(
            null, Guid.NewGuid(), null, nearest));
    }

    [Fact]
    public void Cap_per_vendor_branch_keeps_first_n_and_counts_rejects()
    {
        var branchA = Guid.NewGuid();
        var branchB = Guid.NewGuid();
        (Guid Branch, int Rank)[] ranked =
        [
            (branchA, 1),
            (branchA, 2),
            (branchA, 3),
            (branchB, 1)
        ];

        IReadOnlyList<(Guid Branch, int Rank)> capped = DiscountSuggestionSelection.CapPerVendorBranch(
            ranked,
            item => item.Branch,
            maxPerVendorBranch: 2,
            out int rejected);

        Assert.Equal(1, rejected);
        Assert.Equal(3, capped.Count);
        Assert.Equal(2, capped.Count(item => item.Branch == branchA));
        Assert.Equal(1, capped.Count(item => item.Branch == branchB));
    }
}
