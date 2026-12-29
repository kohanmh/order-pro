using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class OrderQuantityMathTests
{
    [Theory]
    [InlineData(12, 6, 6, 12)]
    [InlineData(5, 13, 6, 18)]
    [InlineData(1, 1, 1, 1)]
    [InlineData(7, 1, 6, 12)]
    public void Simultaneous_first_valid_uses_the_larger_minimum(int productMin, int offerMin, int pack, int expected)
    {
        OrderQuantityDecision bounds = OrderQuantityMath.Describe(
            productMin, offerMin, 0, null, pack, OrderMinimumCombination.Simultaneous);

        Assert.True(bounds.CanPurchase);
        Assert.Equal(expected, bounds.FirstValidQuantity);
        Assert.Equal(Math.Max(productMin, offerMin), bounds.EffectiveMinimum);
    }

    [Fact]
    public void Offer_minimum_replaces_product_minimum_when_that_contract_is_selected()
    {
        OrderQuantityDecision bounds = OrderQuantityMath.Describe(
            12, 6, 0, null, 6, OrderMinimumCombination.OfferWhenPresent);

        Assert.Equal(6, bounds.EffectiveMinimum);
        Assert.Equal(6, bounds.FirstValidQuantity);
    }

    [Fact]
    public void First_valid_above_maximum_cannot_be_purchased()
    {
        OrderQuantityDecision bounds = OrderQuantityMath.Describe(
            13, null, 17, null, 6, OrderMinimumCombination.Simultaneous);

        Assert.False(bounds.CanPurchase);
        Assert.Equal(18, bounds.FirstValidQuantity);
        Assert.Equal(OrderQuantityMath.PurchaseImpossible, bounds.RejectionCode);
    }

    [Fact]
    public void Exact_maximum_is_accepted_and_unlimited_maximum_stays_open()
    {
        OrderQuantityDecision exact = OrderQuantityMath.Evaluate(
            6, null, 18, null, 6, 18, 0, OrderQuantityOperation.Replace, OrderMinimumCombination.Simultaneous);
        OrderQuantityDecision unlimited = OrderQuantityMath.Evaluate(
            6, null, 0, null, 6, 24, 0, OrderQuantityOperation.Replace, OrderMinimumCombination.Simultaneous);

        Assert.True(exact.IsValid);
        Assert.True(unlimited.IsValid);
        Assert.Null(unlimited.Maximum);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Invalid_pack_is_not_coerced_to_one(int pack)
    {
        OrderQuantityDecision bounds = OrderQuantityMath.Describe(
            6, null, 0, null, pack, OrderMinimumCombination.Simultaneous);

        Assert.False(bounds.CanPurchase);
        Assert.Equal(OrderQuantityMath.RulesInvalid, bounds.RejectionCode);
    }

    [Fact]
    public void Zero_offer_minimum_is_absent_and_negative_minimum_is_rejected()
    {
        OrderQuantityDecision absent = OrderQuantityMath.Describe(
            12, 0, 0, null, 6, OrderMinimumCombination.Simultaneous);
        OrderQuantityDecision negative = OrderQuantityMath.Describe(
            12, -1, 0, null, 6, OrderMinimumCombination.Simultaneous);

        Assert.Equal(12, absent.FirstValidQuantity);
        Assert.Equal(OrderQuantityMath.RulesInvalid, negative.RejectionCode);
    }

    [Fact]
    public void Pack_alignment_overflow_is_rejected()
    {
        Assert.False(OrderQuantityMath.TryFirstPackMultiple(int.MaxValue, 6, out _));
    }

    [Fact]
    public void Add_uses_the_combined_quantity_and_does_not_round_the_added_amount()
    {
        OrderQuantityDecision added = OrderQuantityMath.Evaluate(
            12, 6, 0, null, 6, 6, 12, OrderQuantityOperation.Add, OrderMinimumCombination.Simultaneous);
        OrderQuantityDecision unaligned = OrderQuantityMath.Evaluate(
            6, null, 0, null, 6, 5, 0, OrderQuantityOperation.Replace, OrderMinimumCombination.Simultaneous);

        Assert.True(added.IsValid);
        Assert.Equal(18, added.FinalQuantity);
        Assert.False(unaligned.IsValid);
        Assert.Equal(OrderQuantityMath.BelowMinimum, unaligned.RejectionCode);
    }

    [Fact]
    public void Decrease_below_the_first_valid_quantity_requires_delete()
    {
        OrderQuantityDecision decision = OrderQuantityMath.Evaluate(
            12, 6, 0, null, 6, 6, 12, OrderQuantityOperation.Decrease, OrderMinimumCombination.Simultaneous);

        Assert.True(decision.RequiresDelete);
        Assert.Equal(OrderQuantityMath.DeleteRequired, decision.RejectionCode);
    }

    [Fact]
    public void Repeated_increase_stays_on_the_pack()
    {
        OrderQuantityDecision first = OrderQuantityMath.Evaluate(
            12, 6, 30, null, 6, 12, 0, OrderQuantityOperation.Replace, OrderMinimumCombination.Simultaneous);
        OrderQuantityDecision second = OrderQuantityMath.Evaluate(
            12, 6, 30, null, 6, 6, 12, OrderQuantityOperation.Add, OrderMinimumCombination.Simultaneous);
        OrderQuantityDecision third = OrderQuantityMath.Evaluate(
            12, 6, 30, null, 6, 6, 18, OrderQuantityOperation.Add, OrderMinimumCombination.Simultaneous);
        OrderQuantityDecision over = OrderQuantityMath.Evaluate(
            12, 6, 30, null, 6, 6, 30, OrderQuantityOperation.Add, OrderMinimumCombination.Simultaneous);

        Assert.Equal(12, first.FinalQuantity);
        Assert.Equal(18, second.FinalQuantity);
        Assert.Equal(24, third.FinalQuantity);
        Assert.False(over.IsValid);
        Assert.Equal(OrderQuantityMath.AboveMaximum, over.RejectionCode);
    }

    [Fact]
    public void Shared_bounds_do_not_depend_on_sql()
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        int last = 0;
        for (int i = 0; i < 100_000; i++)
        {
            last = OrderQuantityMath.Describe(12, 6, 0, null, 6, OrderMinimumCombination.Simultaneous).FirstValidQuantity ?? 0;
        }

        timer.Stop();
        Assert.Equal(12, last);
        Assert.True(timer.ElapsedMilliseconds < 5_000);
    }
}