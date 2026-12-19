using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class DiscountSuggestionStockTests
{
    [Fact]
    public void Unrelated_out_of_stock_line_does_not_reject_independent_suggestion()
    {
        Candidate target = Existing("aaaaaaaa-0000-0000-0000-000000000001", quantity: 10);
        Candidate unrelated = Existing("aaaaaaaa-0000-0000-0000-000000000002", quantity: 1);
        CandidateSaving suggestion = Saving(target, targetQuantity: 12);
        InventoryAvailabilityLookup stock = Lookup(
            (target.Offer.ProductId, target.Offer.VendorBranchId, 20m),
            (unrelated.Offer.ProductId, unrelated.Offer.VendorBranchId, 0m));

        DiscountSuggestionStockOutcome outcome = DiscountSuggestionStock.Evaluate(
            suggestion,
            [target],
            stock);

        Assert.Equal(DiscountSuggestionStockOutcome.Available, outcome);
    }

    [Fact]
    public void Target_quantity_plus_cart_quantity_must_fit_available_stock()
    {
        Candidate target = Existing("aaaaaaaa-0000-0000-0000-000000000001", quantity: 10);
        CandidateSaving suggestion = Saving(target, targetQuantity: 15);
        InventoryAvailabilityLookup stock = Lookup(
            (target.Offer.ProductId, target.Offer.VendorBranchId, 12m));

        Assert.Equal(
            DiscountSuggestionStockOutcome.Insufficient,
            DiscountSuggestionStock.Evaluate(suggestion, [target], stock));
    }

    [Fact]
    public void Exact_available_quantity_is_purchasable()
    {
        Candidate target = Existing("aaaaaaaa-0000-0000-0000-000000000001", quantity: 10);
        CandidateSaving suggestion = Saving(target, targetQuantity: 12);
        InventoryAvailabilityLookup stock = Lookup(
            (target.Offer.ProductId, target.Offer.VendorBranchId, 12m));

        Assert.Equal(
            DiscountSuggestionStockOutcome.Available,
            DiscountSuggestionStock.Evaluate(suggestion, [target], stock));
    }

    [Fact]
    public void Lookup_failure_is_not_treated_as_zero_stock()
    {
        Candidate target = Existing("aaaaaaaa-0000-0000-0000-000000000001", quantity: 10);
        CandidateSaving suggestion = Saving(target, targetQuantity: 12);
        var key = new InventoryAvailabilityKey(target.Offer.ProductId, target.Offer.VendorBranchId);
        var stock = new InventoryAvailabilityLookup(
            new Dictionary<InventoryAvailabilityKey, decimal>(),
            new HashSet<InventoryAvailabilityKey> { key });

        Assert.Equal(
            DiscountSuggestionStockOutcome.LookupFailed,
            DiscountSuggestionStock.Evaluate(suggestion, [target], stock));
        Assert.True(DiscountSuggestionStock.TargetIsReachable(
            new CandidateTargetPlan(target, 12),
            stock));
        Assert.Equal(
            CartDiscountSuggestionBlockedReasons.InventoryUnavailable,
            DiscountSuggestionStock.ClassifyCartLine(
                new CurrentCartItem(target.ItemId, target.Offer.ProductId, target.Offer.VendorProductId, target.Offer.VendorBranchId, 10),
                permitted: true,
                stock));
    }

    [Fact]
    public void Shared_stock_sums_remaining_eligible_lines_and_targets()
    {
        var productId = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001");
        var branchId = Guid.Parse("cccccccc-0000-0000-0000-000000000001");
        Candidate first = Existing(productId, branchId, "dddddddd-0000-0000-0000-000000000001", 4);
        Candidate second = Existing(productId, branchId, "dddddddd-0000-0000-0000-000000000002", 4);
        CandidateSaving suggestion = Saving(first, targetQuantity: 6);
        InventoryAvailabilityLookup stock = Lookup((productId, branchId, 9m));

        Assert.Equal(
            DiscountSuggestionStockOutcome.Insufficient,
            DiscountSuggestionStock.Evaluate(suggestion, [first, second], stock));
    }

    [Fact]
    public void Other_branch_stock_is_not_used()
    {
        Candidate target = Existing("aaaaaaaa-0000-0000-0000-000000000001", quantity: 2);
        CandidateSaving suggestion = Saving(target, targetQuantity: 4);
        InventoryAvailabilityLookup stock = Lookup(
            (target.Offer.ProductId, Guid.Parse("ffffffff-0000-0000-0000-000000000099"), 100m));

        Assert.Equal(
            DiscountSuggestionStockOutcome.LookupFailed,
            DiscountSuggestionStock.Evaluate(suggestion, [target], stock));
    }

    [Fact]
    public void Classify_distinguishes_out_of_stock_and_insufficient_stock()
    {
        var item = new CurrentCartItem(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            3);
        Guid branchId = item.VendorBranchId.GetValueOrDefault();
        Assert.Equal(
            CartDiscountSuggestionBlockedReasons.OutOfStock,
            DiscountSuggestionStock.ClassifyCartLine(
                item,
                permitted: true,
                Lookup((item.ProductId, branchId, 0m))));
        Assert.Equal(
            CartDiscountSuggestionBlockedReasons.InsufficientStock,
            DiscountSuggestionStock.ClassifyCartLine(
                item,
                permitted: true,
                Lookup((item.ProductId, branchId, 2m))));
        Assert.Equal(
            CartDiscountSuggestionBlockedReasons.ProductNotAllowed,
            DiscountSuggestionStock.ClassifyCartLine(
                item,
                permitted: false,
                Lookup((item.ProductId, branchId, 10m))));
        Assert.Equal(
            CartDiscountSuggestionBlockedReasons.InvalidVendorBranch,
            DiscountSuggestionStock.ClassifyCartLine(
                item with { VendorBranchId = null },
                permitted: true,
                Lookup((item.ProductId, branchId, 10m))));
    }

    [Fact]
    public void Two_unrelated_insufficient_lines_do_not_reject_an_independent_suggestion()
    {
        Candidate target = Existing("aaaaaaaa-0000-0000-0000-000000000001", quantity: 10);
        Candidate firstBlocked = Existing("aaaaaaaa-0000-0000-0000-000000000002", quantity: 3);
        Candidate secondBlocked = Existing("aaaaaaaa-0000-0000-0000-000000000003", quantity: 3);
        CandidateSaving suggestion = Saving(target, targetQuantity: 12);
        InventoryAvailabilityLookup stock = Lookup(
            (target.Offer.ProductId, target.Offer.VendorBranchId, 20m),
            (firstBlocked.Offer.ProductId, firstBlocked.Offer.VendorBranchId, 1m),
            (secondBlocked.Offer.ProductId, secondBlocked.Offer.VendorBranchId, 1m));

        Assert.Equal(
            CartDiscountSuggestionBlockedReasons.InsufficientStock,
            DiscountSuggestionStock.ClassifyCartLine(
                new CurrentCartItem(
                    firstBlocked.ItemId,
                    firstBlocked.Offer.ProductId,
                    firstBlocked.Offer.VendorProductId,
                    firstBlocked.Offer.VendorBranchId,
                    firstBlocked.CurrentQuantity),
                permitted: true,
                stock));
        Assert.Equal(
            DiscountSuggestionStockOutcome.Available,
            DiscountSuggestionStock.Evaluate(suggestion, [target], stock));
    }

    private static CandidateSaving Saving(Candidate candidate, int targetQuantity)
    {
        var target = new CandidateTarget(candidate, candidate.Offer, targetQuantity, candidate.UnitPriceMinorUnits);
        return CandidateSaving.FromPreview(target, currentPreview: null, targetPreview: null);
    }

    private static Candidate Existing(string productId, int quantity) =>
        Existing(
            Guid.Parse(productId),
            Guid.Parse("cccccccc-0000-0000-0000-000000000001"),
            Guid.NewGuid().ToString(),
            quantity);

    private static Candidate Existing(Guid productId, Guid branchId, string itemId, int quantity)
    {
        var offer = new VerifiedQuote(
            Guid.Parse(itemId.Length == 36 ? itemId : Guid.NewGuid().ToString()),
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
