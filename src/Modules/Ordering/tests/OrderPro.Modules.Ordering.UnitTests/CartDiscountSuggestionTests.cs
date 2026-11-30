using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class CartDiscountSuggestionTests
{
    [Fact]
    public async Task RepeatedOfferAndTargetQuantityLoadsOnceButDifferentTierLoadsSeparately()
    {
        var lookup = new SuggestionRequestLookup<(Guid OfferId, int Quantity), int>();
        var offerId = Guid.NewGuid();
        int calls = 0;
        Task<Result<int>> Load() => Task.FromResult(Result.Success(Interlocked.Increment(ref calls)));

        Task<Result<int>>[] repeated =
        [
            lookup.GetAsync((offerId, 4), Load),
            lookup.GetAsync((offerId, 4), Load),
            lookup.GetAsync((offerId, 12), Load)
        ];
        Result<int>[] results = await Task.WhenAll(repeated);

        Assert.Equal(2, calls);
        Assert.Equal(2, lookup.LoadCount);
        Assert.Equal(results[0].Value, results[1].Value);
        Assert.NotEqual(results[0].Value, results[2].Value);
    }

    [Fact]
    public async Task Batch_quotes_are_reused_without_merging_different_target_quantities()
    {
        var lookup = new SuggestionRequestLookup<(Guid OfferId, int Quantity), int>();
        var offerId = Guid.NewGuid();
        lookup.Seed((offerId, 4), 400);
        lookup.Seed((offerId, 12), 1200);
        int calls = 0;
        Task<Result<int>> Load() => Task.FromResult(Result.Success(++calls));

        Assert.Equal(400, (await lookup.GetAsync((offerId, 4), Load)).Value);
        Assert.Equal(1200, (await lookup.GetAsync((offerId, 12), Load)).Value);
        Assert.Equal(0, calls);
        Assert.Equal(0, lookup.LoadCount);
    }

    [Fact]
    public void OnlyExactlyEquivalentQuoteInputsShareOneAlternative()
    {
        var itemId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        DiscountQuoteLine line = new(itemId, productId, vendorId, 4, 1_000, 1, [], branchId);
        DiscountQuoteAlternative[] alternatives =
        [
            new(Guid.NewGuid(), [line]),
            new(Guid.NewGuid(), [line]),
            new(Guid.NewGuid(), [line with { ItemId = Guid.NewGuid() }]),
            new(Guid.NewGuid(), [line with { VendorBranchId = Guid.NewGuid() }]),
            new(Guid.NewGuid(), [line with { Quantity = 5 }])
        ];

        (DiscountQuoteAlternative[] distinct, IReadOnlyDictionary<Guid, Guid> keys) =
            DiscountSuggestionQuoteDeduplication.Deduplicate(alternatives);

        Assert.Equal(4, distinct.Length);
        Assert.Equal(alternatives[0].Key, keys[alternatives[1].Key]);
        Assert.Equal(alternatives[2].Key, keys[alternatives[2].Key]);
        Assert.Equal(alternatives[3].Key, keys[alternatives[3].Key]);
        Assert.Equal(alternatives[4].Key, keys[alternatives[4].Key]);
    }

    [Fact]
    public void CustomerBenefitUsesFinalCartDiscountAndPayableDifference()
    {
        CheckoutDiscountQuote baseline = Quote(subtotal: 1_000_000, discount: 100_000);
        CheckoutDiscountQuote target = Quote(subtotal: 1_500_000, discount: 250_000);

        CustomerBenefit benefit = CustomerBenefitPolicy.Calculate(target, baseline);

        Assert.Equal(150_000, benefit.IncrementalSavingsMinorUnits);
        Assert.Equal(350_000, benefit.AdditionalPayableMinorUnits);
        Assert.Equal(150_000m / 350_000m, benefit.SavingsRate);
    }

    [Fact]
    public void FreeCustomerBenefitRanksAsTheHighestEfficiency()
    {
        CheckoutDiscountQuote baseline = Quote(subtotal: 1_000_000, discount: 0);
        CheckoutDiscountQuote target = Quote(subtotal: 1_100_000, discount: 100_000);

        CustomerBenefit benefit = CustomerBenefitPolicy.Calculate(target, baseline);

        Assert.Equal(100_000, benefit.IncrementalSavingsMinorUnits);
        Assert.Equal(0, benefit.AdditionalPayableMinorUnits);
        Assert.Equal(100_000, benefit.SavingsRate);
    }

    [Fact]
    public void Existing_item_at_last_discount_tier_does_not_get_a_plus_one_target()
    {
        int target = DiscountSuggestionTargetPolicy.Resolve(
            isExisting: true,
            currentQuantity: 8,
            initialQuantity: 8,
            suggestedQuantity: 8,
            packSize: 24,
            maxOrderQuantity: 1_000);

        Assert.Equal(8, target);
    }

    [Fact]
    public void Existing_item_in_tier_gap_targets_the_real_next_tier()
    {
        int target = DiscountSuggestionTargetPolicy.Resolve(
            isExisting: true,
            currentQuantity: 4,
            initialQuantity: 4,
            suggestedQuantity: 5,
            packSize: 1,
            maxOrderQuantity: 1_000);

        Assert.Equal(5, target);
    }

    [Fact]
    public void Equivalent_purchase_actions_have_the_same_deduplication_key()
    {
        var product = Guid.NewGuid();
        var unchangedProduct = Guid.NewGuid();
        string singleProductKey = DiscountSuggestionDeduplicationPolicy.Key(
        [
            new DiscountSuggestionTargetIdentity(product, 1, 3)
        ]);
        string comboKeyWithUnchangedProduct = DiscountSuggestionDeduplicationPolicy.Key(
        [
            new DiscountSuggestionTargetIdentity(unchangedProduct, 2, 2),
            new DiscountSuggestionTargetIdentity(product, 1, 3)
        ]);

        Assert.Equal(singleProductKey, comboKeyWithUnchangedProduct);
    }

    [Fact]
    public void Different_purchase_actions_keep_distinct_deduplication_keys()
    {
        var product = Guid.NewGuid();

        string first = DiscountSuggestionDeduplicationPolicy.Key(
        [
            new DiscountSuggestionTargetIdentity(product, 1, 3)
        ]);
        string second = DiscountSuggestionDeduplicationPolicy.Key(
        [
            new DiscountSuggestionTargetIdentity(product, 1, 4)
        ]);

        Assert.NotEqual(first, second);
    }

    private static CheckoutDiscountQuote Quote(long subtotal, long discount) =>
        new(subtotal, discount, subtotal - discount, []);
}
