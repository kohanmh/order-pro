using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class CartDiscountSuggestionTests
{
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
