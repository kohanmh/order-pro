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

    [Fact]
    public void Take_next_tier_then_independent_keeps_six_plus_four_under_ten()
    {
        // 6 distinct next-tier plans + 8 independent → take 10 => 6 next + 4 independent.
        (string Kind, Guid? Plan, long Purchase, long Savings, int Units, Guid Key)[] ranked =
        [
            .. Enumerable.Range(0, 6).Select(i => (
                CartDiscountSuggestionKinds.NextTier,
                (Guid?)Guid.NewGuid(),
                (long)(100 + i),
                (long)(90 - i),
                1,
                Guid.NewGuid())),
            .. Enumerable.Range(0, 8).Select(i => (
                CartDiscountSuggestionKinds.IndependentDiscount,
                (Guid?)null,
                (long)(200 + i),
                (long)(80 - i),
                1,
                Guid.NewGuid()))
        ];

        IReadOnlyList<(string Kind, Guid? Plan, long Purchase, long Savings, int Units, Guid Key)> capped =
            DiscountSuggestionSelection.TakeNextTierThenIndependent(
                ranked,
                item => item.Kind,
                item => item.Plan,
                item => item.Purchase,
                item => item.Savings,
                item => item.Units,
                item => item.Key,
                maxTotal: 10,
                out int rejected);

        Assert.Equal(4, rejected);
        Assert.Equal(10, capped.Count);
        Assert.Equal(6, capped.Count(item => item.Kind == CartDiscountSuggestionKinds.NextTier));
        Assert.Equal(4, capped.Count(item => item.Kind == CartDiscountSuggestionKinds.IndependentDiscount));
        Assert.Equal(
            CartDiscountSuggestionKinds.NextTier,
            capped[0].Kind);
        Assert.Equal(
            CartDiscountSuggestionKinds.IndependentDiscount,
            capped[6].Kind);
    }

    [Fact]
    public void Take_next_tier_keeps_non_equivalent_alternatives_for_same_plan()
    {
        var plan = Guid.NewGuid();
        (string Kind, Guid? Plan, long Purchase, long Savings, int Units, Guid Key)[] ranked =
        [
            (CartDiscountSuggestionKinds.NextTier, plan, 100, 40, 2, Guid.NewGuid()),
            (CartDiscountSuggestionKinds.NextTier, plan, 150, 50, 3, Guid.NewGuid()),
            (CartDiscountSuggestionKinds.NextTier, plan, 100, 40, 2, Guid.NewGuid()), // same money, different product
            (CartDiscountSuggestionKinds.IndependentDiscount, null, 200, 10, 1, Guid.NewGuid())
        ];

        IReadOnlyList<(string Kind, Guid? Plan, long Purchase, long Savings, int Units, Guid Key)> capped =
            DiscountSuggestionSelection.TakeNextTierThenIndependent(
                ranked,
                item => item.Kind,
                item => item.Plan,
                item => item.Purchase,
                item => item.Savings,
                item => item.Units,
                item => item.Key,
                maxTotal: 10,
                out int rejected);

        Assert.Equal(0, rejected);
        Assert.Equal(4, capped.Count);
        Assert.Equal(3, capped.Count(item => item.Kind == CartDiscountSuggestionKinds.NextTier));
        Assert.Equal(1, capped.Count(item => item.Kind == CartDiscountSuggestionKinds.IndependentDiscount));
        Assert.Equal(100, capped[0].Purchase);
        // Alternatives keep nextTierSorted order (purchase asc): second 100, then 150.
        Assert.Equal(100, capped[1].Purchase);
        Assert.Equal(150, capped[2].Purchase);
    }

    [Fact]
    public void Identical_purchase_and_savings_do_not_merge_distinct_products()
    {
        var plan = Guid.NewGuid();
        var productA = Guid.NewGuid();
        var productB = Guid.NewGuid();
        (string Kind, Guid? Plan, long Purchase, long Savings, int Units, Guid Key)[] ranked =
        [
            (CartDiscountSuggestionKinds.NextTier, plan, 100_000, 40_000, 2, productA),
            (CartDiscountSuggestionKinds.NextTier, plan, 100_000, 40_000, 2, productB)
        ];

        IReadOnlyList<(string Kind, Guid? Plan, long Purchase, long Savings, int Units, Guid Key)> capped =
            DiscountSuggestionSelection.TakeNextTierThenIndependent(
                ranked,
                item => item.Kind,
                item => item.Plan,
                item => item.Purchase,
                item => item.Savings,
                item => item.Units,
                item => item.Key,
                maxTotal: 10,
                out int rejected);

        Assert.Equal(0, rejected);
        Assert.Equal(2, capped.Count);
        Assert.Contains(capped, item => item.Key == productA);
        Assert.Contains(capped, item => item.Key == productB);
    }

    [Fact]
    public void Twelve_next_tier_plans_cap_at_ten()
    {
        (string Kind, Guid? Plan, long Purchase, long Savings, int Units, Guid Key)[] ranked =
        [
            .. Enumerable.Range(0, 12).Select(i => (
                CartDiscountSuggestionKinds.NextTier,
                (Guid?)Guid.NewGuid(),
                (long)(100 + i),
                (long)(90 - i),
                1,
                Guid.NewGuid()))
        ];

        IReadOnlyList<(string Kind, Guid? Plan, long Purchase, long Savings, int Units, Guid Key)> capped =
            DiscountSuggestionSelection.TakeNextTierThenIndependent(
                ranked,
                item => item.Kind,
                item => item.Plan,
                item => item.Purchase,
                item => item.Savings,
                item => item.Units,
                item => item.Key,
                maxTotal: 10,
                out int rejected);

        Assert.Equal(2, rejected);
        Assert.Equal(10, capped.Count);
        Assert.All(capped, item => Assert.Equal(CartDiscountSuggestionKinds.NextTier, item.Kind));
    }
}
