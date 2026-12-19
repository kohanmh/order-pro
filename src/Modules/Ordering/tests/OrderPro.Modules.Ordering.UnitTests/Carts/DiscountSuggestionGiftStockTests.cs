using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class DiscountSuggestionGiftStockTests
{
    [Fact]
    public void Unlocked_gift_with_available_option_is_kept()
    {
        Candidate target = Existing(quantity: 10);
        CandidateSaving suggestion = Saving(target, 12);
        var giftProduct = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000099");
        CheckoutDiscountQuote baseline = Quote([]);
        CheckoutDiscountQuote proposed = Quote(
        [
            Gift(giftProduct, quantity: 1)
        ]);
        InventoryAvailabilityLookup stock = Lookup((giftProduct, target.Offer.VendorBranchId, 1m));

        Assert.Equal(
            DiscountSuggestionStockOutcome.Available,
            DiscountSuggestionGiftStock.IsSelectable(proposed, baseline, suggestion, [target], stock));
    }

    [Fact]
    public void Unlocked_gift_without_stock_is_rejected_without_falling_back()
    {
        Candidate target = Existing(quantity: 10);
        CandidateSaving suggestion = Saving(target, 12);
        var giftProduct = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000099");
        CheckoutDiscountQuote proposed = Quote([Gift(giftProduct, quantity: 1)]);
        InventoryAvailabilityLookup stock = Lookup((giftProduct, target.Offer.VendorBranchId, 0m));

        Assert.Equal(
            DiscountSuggestionStockOutcome.Insufficient,
            DiscountSuggestionGiftStock.IsSelectable(proposed, Quote([]), suggestion, [target], stock));
    }

    [Fact]
    public void Alternate_gift_option_keeps_the_suggestion()
    {
        Candidate target = Existing(quantity: 10);
        CandidateSaving suggestion = Saving(target, 12);
        var missing = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000091");
        var available = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000092");
        var reward = new CheckoutVolumeReward(
            Guid.NewGuid(),
            target.Offer.VendorId,
            Guid.NewGuid(),
            "Carton",
            "GiftChoice",
            null,
            null,
            [
                new CheckoutVolumeGiftOption(Guid.NewGuid(), [new CheckoutVolumeGiftItem(missing, 1, "piece")]),
                new CheckoutVolumeGiftOption(Guid.NewGuid(), [new CheckoutVolumeGiftItem(available, 1, "piece")])
            ]);
        var proposed = new CheckoutDiscountQuote(1000, 100, 900, []) { VolumeRewards = [reward] };
        InventoryAvailabilityLookup stock = Lookup(
            (missing, target.Offer.VendorBranchId, 0m),
            (available, target.Offer.VendorBranchId, 2m));

        Assert.Equal(
            DiscountSuggestionStockOutcome.Available,
            DiscountSuggestionGiftStock.IsSelectable(proposed, Quote([]), suggestion, [target], stock));
    }

    [Fact]
    public void Gift_lookup_failure_is_not_treated_as_zero_stock()
    {
        Candidate target = Existing(quantity: 10);
        CandidateSaving suggestion = Saving(target, 12);
        var giftProduct = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000099");
        var key = new InventoryAvailabilityKey(giftProduct, target.Offer.VendorBranchId);
        var stock = new InventoryAvailabilityLookup(
            new Dictionary<InventoryAvailabilityKey, decimal>(),
            new HashSet<InventoryAvailabilityKey> { key });

        Assert.Equal(
            DiscountSuggestionStockOutcome.LookupFailed,
            DiscountSuggestionGiftStock.IsSelectable(
                Quote([Gift(giftProduct, 1)]),
                Quote([]),
                suggestion,
                [target],
                stock));
    }

    private static CheckoutDiscountQuote Quote(IReadOnlyList<CheckoutVolumeReward> rewards) =>
        new(1000, 0, 1000, []) { VolumeRewards = rewards };

    private static CheckoutVolumeReward Gift(Guid productId, int quantity) =>
        new(
            Guid.NewGuid(),
            Guid.Parse("eeeeeeee-0000-0000-0000-000000000001"),
            Guid.NewGuid(),
            "Carton",
            "GiftChoice",
            null,
            null,
            [new CheckoutVolumeGiftOption(Guid.NewGuid(), [new CheckoutVolumeGiftItem(productId, quantity, "piece")])]);

    private static CandidateSaving Saving(Candidate candidate, int targetQuantity)
    {
        var target = new CandidateTarget(candidate, candidate.Offer, targetQuantity, candidate.UnitPriceMinorUnits);
        return CandidateSaving.FromPreview(target, currentPreview: null, targetPreview: null);
    }

    private static Candidate Existing(int quantity)
    {
        var productId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
        var branchId = Guid.Parse("cccccccc-0000-0000-0000-000000000001");
        var offer = new VerifiedQuote(
            Guid.NewGuid(),
            productId,
            Guid.Parse("eeeeeeee-0000-0000-0000-000000000001"),
            branchId,
            Guid.NewGuid(),
            1000m,
            800m,
            "branch",
            "ref",
            "Vendor",
            "IRR",
            DateTime.UtcNow,
            DateTime.UtcNow.AddDays(-1),
            null,
            null,
            null,
            null);
        var facts = new CatalogDiscountFacts(
            productId, "Product", "SKU", "piece", 1, 1000, 1, 1, 0m, [], null, null);
        return new Candidate(Guid.NewGuid(), offer, facts, quantity, quantity, 1000);
    }

    private static InventoryAvailabilityLookup Lookup(
        params (Guid ProductId, Guid BranchId, decimal Quantity)[] rows) =>
        new(
            rows.ToDictionary(
                row => new InventoryAvailabilityKey(row.ProductId, row.BranchId),
                row => row.Quantity),
            new HashSet<InventoryAvailabilityKey>());
}