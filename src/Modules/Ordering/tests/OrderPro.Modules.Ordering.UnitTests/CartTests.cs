using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class CartTests
{
    [Fact]
    public void CartRejectsMoreThanFiveCoupons()
    {
        DateTime now = DateTime.UtcNow;
        Cart cart = OrderingFactory.Value(Cart.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), now));

        Result result = cart.SetCoupons(["A", "B", "C", "D", "E", "F"], now);

        Assert.True(result.IsFailure);
        Assert.Equal(CartErrors.InvalidCoupons.Code, result.Error.Code);
    }

    [Fact]
    public void CheckoutTaxUsesPostDiscountAmountAndHalfUpRounding()
    {
        Result<long> discounted = CheckoutTaxCalculator.Calculate(105, 5, 7.5m);
        Result<long> fullRate = CheckoutTaxCalculator.Calculate(25, 0, 10m);

        Assert.True(discounted.IsSuccess);
        Assert.Equal(8, discounted.Value);
        Assert.True(fullRate.IsSuccess);
        Assert.Equal(3, fullRate.Value);
    }

    [Fact]
    public void CouponCodesAreCanonicalAndUnique()
    {
        DateTime now = DateTime.UtcNow;
        Cart cart = OrderingFactory.Value(Cart.Create(Guid.NewGuid(), Guid.NewGuid(), null, now));

        Result result = cart.SetCoupons([" summer ", "SUMMER", "vip"], now);

        Assert.True(result.IsSuccess);
        Assert.Equal("SUMMER,VIP", cart.CouponCodes);
    }

    [Fact]
    public void CartPriceSnapshotUsesHalfOpenValidity()
    {
        DateTime at = DateTime.UtcNow;
        CartItem item = OrderingFactory.Value(CartItem.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            2,
            100,
            "IRR",
            at,
            at.AddMinutes(-1),
            at.AddMinutes(1)));

        Assert.True(item.IsQuoteValid(at));
        Assert.False(item.IsQuoteValid(at.AddMinutes(1)));
        Assert.Equal(200, item.TotalMinorUnits);
    }

    [Fact]
    public void InvalidQuoteSnapshotIsRejected()
    {
        DateTime now = DateTime.UtcNow;
        Result<CartItem> result = CartItem.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            100,
            "IRR",
            now,
            now.AddMinutes(1),
            null);

        Assert.True(result.IsFailure);
        Assert.Equal(CartErrors.InvalidQuoteWindow.Code, result.Error.Code);
    }

    [Fact]
    public void QuantityMustRespectProductOfferAndPackRules()
    {
        DateTime now = DateTime.UtcNow;
        Result<CartItem> result = CartItem.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            7,
            100,
            "IRR",
            now,
            now.AddMinutes(-1),
            null,
            6,
            0,
            6,
            5);

        Assert.True(result.IsFailure);
        Assert.Equal(CartErrors.InvalidQuantity.Code, result.Error.Code);
    }

    [Fact]
    public void Effective_supplier_minimum_overrides_product_minimum()
    {
        DateTime now = DateTime.UtcNow;
        Result<CartItem> result = CartItem.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            3,
            100,
            "IRR",
            now,
            now.AddMinutes(-1),
            null,
            6,
            0,
            3,
            3);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.Quantity);
    }

    [Fact]
    public void Zero_supplier_minimum_falls_back_to_product_minimum()
    {
        DateTime now = DateTime.UtcNow;
        Result<CartItem> result = CartItem.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            12,
            100,
            "IRR",
            now,
            now.AddMinutes(-1),
            null,
            1,
            120,
            12,
            0);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.OfferMinimumQuantity);
    }

    [Fact]
    public void RemoveOnePackDeletesAtEffectiveMinimum()
    {
        DateTime now = DateTime.UtcNow;
        CartItem item = OrderingFactory.Value(CartItem.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            12,
            100,
            "IRR",
            now,
            now.AddMinutes(-1),
            null,
            6,
            0,
            6,
            10));

        Result<bool> decremented = item.DecrementOnePack();

        Assert.True(decremented.IsSuccess);
        Assert.False(decremented.Value);
        Assert.Equal(12, item.Quantity);
    }

    [Fact]
    public void RemoveOnePackKeepsValidRemainder()
    {
        DateTime now = DateTime.UtcNow;
        CartItem item = OrderingFactory.Value(CartItem.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            18,
            100,
            "IRR",
            now,
            now.AddMinutes(-1),
            null,
            6,
            0,
            6,
            10));

        Result<bool> decremented = item.DecrementOnePack();

        Assert.True(decremented.IsSuccess);
        Assert.True(decremented.Value);
        Assert.Equal(12, item.Quantity);
    }
}
