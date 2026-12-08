using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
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
    public void Same_cart_line_with_target_qty_12_and_24_keeps_independent_quote_keys()
    {
        // Stage root cause: CandidateSaving.Key used CartItemId, so 12 and 24
        // collapsed into one dictionary key and Deduplicate threw on Add.
        var itemId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var key12 = Guid.NewGuid();
        var key24 = Guid.NewGuid();
        DiscountQuoteLine baseline = new(itemId, productId, vendorId, 10, 1_000, 1, [], branchId);
        DiscountQuoteAlternative[] alternatives =
        [
            new(Guid.NewGuid(), [baseline]),
            new(key12, [baseline with { Quantity = 12 }]),
            new(key24, [baseline with { Quantity = 24 }])
        ];

        (DiscountQuoteAlternative[] distinct, IReadOnlyDictionary<Guid, Guid> keys) =
            DiscountSuggestionQuoteDeduplication.Deduplicate(alternatives);

        Assert.Equal(3, distinct.Length);
        Assert.Equal(key12, keys[key12]);
        Assert.Equal(key24, keys[key24]);
        Assert.NotEqual(keys[key12], keys[key24]);
    }

    [Fact]
    public void Duplicate_quote_keys_with_different_line_signatures_fail_loudly()
    {
        var key = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        DiscountQuoteLine twelve = new(itemId, productId, null, 12, 1_000, 1, []);
        DiscountQuoteLine twentyFour = twelve with { Quantity = 24 };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            DiscountSuggestionQuoteDeduplication.Deduplicate(
            [
                new DiscountQuoteAlternative(key, [twelve]),
                new DiscountQuoteAlternative(key, [twentyFour])
            ]));

        Assert.Contains(key.ToString("D"), error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Identical_financial_inputs_share_one_quote_without_dropping_option_keys()
    {
        var itemId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        DiscountQuoteLine line = new(itemId, productId, null, 12, 1_000, 1, []);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        (DiscountQuoteAlternative[] distinct, IReadOnlyDictionary<Guid, Guid> keys) =
            DiscountSuggestionQuoteDeduplication.Deduplicate(
            [
                new DiscountQuoteAlternative(first, [line]),
                new DiscountQuoteAlternative(second, [line])
            ]);

        Assert.Single(distinct);
        Assert.Equal(keys[first], keys[second]);
        Assert.Equal(distinct[0].Key, keys[first]);
    }

    [Fact]
    public void Quote_result_mapping_never_assigns_another_options_quote()
    {
        var itemId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var key12 = Guid.NewGuid();
        var key24 = Guid.NewGuid();
        DiscountQuoteLine twelve = new(itemId, productId, null, 12, 1_000, 1, []);
        DiscountQuoteLine twentyFour = twelve with { Quantity = 24 };
        (DiscountQuoteAlternative[] distinct, IReadOnlyDictionary<Guid, Guid> keys) =
            DiscountSuggestionQuoteDeduplication.Deduplicate(
            [
                new DiscountQuoteAlternative(key12, [twelve]),
                new DiscountQuoteAlternative(key24, [twentyFour])
            ]);

        var distinctQuotes = new Dictionary<Guid, long>
        {
            [keys[key12]] = 100,
            [keys[key24]] = 400
        };
        var mapped = keys.ToDictionary(pair => pair.Key, pair => distinctQuotes[pair.Value]);

        Assert.Equal(100, mapped[key12]);
        Assert.Equal(400, mapped[key24]);
        Assert.Equal(2, distinct.Length);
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

    [Fact]
    public void Handler_quote_pipeline_keeps_independent_keys_for_same_item_tiers()
    {
        // Mirrors GetCartDiscountSuggestions BuildSuggestionsAsync alternative
        // construction after the Stage 500 (keys.Add collision on ItemId).
        var itemId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        DiscountQuoteLine current = new(itemId, productId, vendorId, 10, 7_000_000, 1, [], branchId);
        var baselineKey = Guid.NewGuid();
        var nearKey = Guid.NewGuid();
        var farKey = Guid.NewGuid();
        DiscountQuoteAlternative[] alternatives =
        [
            new(baselineKey, [current]),
            new(nearKey, [current with { Quantity = 12 }]),
            new(farKey, [current with { Quantity = 24 }])
        ];

        (DiscountQuoteAlternative[] distinct, IReadOnlyDictionary<Guid, Guid> quoteKeys) =
            DiscountSuggestionQuoteDeduplication.Deduplicate(alternatives);

        Dictionary<Guid, long> engagementQuotes = distinct.ToDictionary(
            alternative => alternative.Key,
            alternative => alternative.Lines[0].Quantity * 100L);
        var mapped = quoteKeys.ToDictionary(
            pair => pair.Key,
            pair => engagementQuotes[pair.Value]);

        Assert.Equal(3, distinct.Length);
        Assert.Equal(1200, mapped[nearKey]);
        Assert.Equal(2400, mapped[farKey]);
        Assert.NotEqual(mapped[nearKey], mapped[farKey]);
    }

    [Fact]
    public void Carton_volume_plans_keep_near_and_far_tiers_for_same_cart_line()
    {
        var itemId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var vendorProductId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var discountId = Guid.NewGuid();
        var offer = new VerifiedQuote(
            vendorProductId,
            productId,
            vendorId,
            branchId,
            Guid.NewGuid(),
            1_000_000m,
            0m,
            "vendor_price",
            "test",
            "Vendor",
            "IRR",
            DateTime.UnixEpoch,
            DateTime.UnixEpoch,
            null,
            1,
            null,
            null);
        var facts = new CatalogDiscountFacts(
            productId, "Goods", "SKU", "piece", 1, 1000, 1, 1, 0m, [], null, null);
        var candidate = new GetCartDiscountSuggestionsQueryHandler.Candidate(
            itemId,
            offer,
            facts,
            CurrentQuantity: 10,
            Quantity: 10,
            UnitPriceMinorUnits: 1_000_000);
        var scheme = new DiscountCartonVolumeCandidate(
            discountId,
            "Carton volume",
            [productId],
            [
                new DiscountCartonVolumeTier(12m, 23m, 0m, 4m),
                new DiscountCartonVolumeTier(24m, null, 0m, 8m)
            ],
            IsPercentReward: true);

        GetCartDiscountSuggestionsQueryHandler.CandidateTargetPlan[] plans =
            GetCartDiscountSuggestionsQueryHandler.BuildCartonVolumeTargetPlans(
                [scheme],
                [candidate],
                branchId,
                allowedProductIds: null);

        Assert.Equal(2, plans.Length);
        Assert.Contains(plans, plan => plan.TargetQuantity == 12 && plan.TargetCartonShare == 12m);
        Assert.Contains(plans, plan => plan.TargetQuantity == 24 && plan.TargetCartonShare == 24m);
        Assert.All(plans, plan => Assert.Equal(itemId, plan.Candidate.ItemId));
    }

    private static CheckoutDiscountQuote Quote(long subtotal, long discount) =>
        new(subtotal, discount, subtotal - discount, []);
}
