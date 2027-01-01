using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Checkout;

namespace OrderPro.Modules.Ordering.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineAllowedBehaviorTests
{
    [Fact]
    public void Checkout_strips_1000_at_10_percent_to_whole_rials_then_retaxes_to_list()
    {
        long net = TaxInclusivePricing.NetMinorUnits(
            CommerceBaselineFixtures.ListedGross1000,
            CommerceBaselineFixtures.Tax10);
        long tax = OrderingFactory.Value(CheckoutTaxCalculator.Calculate(net, 0, CommerceBaselineFixtures.Tax10));
        CartDisplayPrices display = CartDisplayPricing.Compute(1000m, 10m, 0m);

        Assert.Equal(909, net);
        Assert.Equal(91, tax);
        Assert.Equal(1000, net + tax);
        Assert.Equal(1000m, display.FinalPrice);
        Assert.Equal(909m, display.BasePrice);
    }

    [Fact]
    public void Inventory_dependency_failure_is_preserved_and_not_converted_to_zero()
    {
        Result unavailable = CartInventory.EnsureAvailable(
            Result.Failure<decimal>(CartErrors.InventoryUnavailable),
            requiredQuantity: 12);
        Result forbidden = CartInventory.EnsureAvailable(
            Result.Failure<decimal>(CartErrors.InventoryForbidden),
            requiredQuantity: 12);

        Assert.Equal(CartErrors.InventoryUnavailable.Code, unavailable.Error.Code);
        Assert.Equal(CartErrors.InventoryForbidden.Code, forbidden.Error.Code);
        Assert.NotEqual(CartErrors.InsufficientStock.Code, unavailable.Error.Code);
    }

    [Fact]
    public void Authorized_branch_short_stock_is_insufficient_even_if_another_branch_would_cover()
    {
        Result result = CartInventory.EnsureAvailable(available: 6m, requiredQuantity: 12);

        Assert.True(result.IsFailure);
        Assert.Equal(CartErrors.InsufficientStock.Code, result.Error.Code);
    }

    [Fact]
    public void Product2_quantity_12_is_pack_valid_when_minimum_is_1()
    {
        CatalogDiscountFacts facts = Facts(productMin: 1, pack: 1, carton: 24);
        VerifiedQuote quote = Quote(offerMin: 1);

        Assert.True(CartPricing.ValidateQuantity(facts, quote, 12).IsSuccess);
        Assert.True(CartPricing.ValidateQuantity(facts, quote, 24).IsSuccess);
    }

    [Fact]
    public void Quantity_must_remain_a_pack_multiple()
    {
        CatalogDiscountFacts facts = Facts(productMin: 12, pack: 6, carton: 12);
        VerifiedQuote quote = Quote(offerMin: 12);

        Result invalid = CartPricing.ValidateQuantity(facts, quote, 13);
        Assert.True(invalid.IsFailure);
        Assert.Contains("مضربی از 6", invalid.Error.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void Cart_item_keeps_product_minimum_and_offer_minimum_as_separate_snapshot_fields()
    {
        Result<Cart> cart = Cart.Create(
            CommerceBaselineFixtures.UserA,
            CommerceBaselineFixtures.CustomerA,
            CommerceBaselineFixtures.Store1,
            CommerceBaselineFixtures.ClockUtc);
        Result<CartItem> item = CartItem.Create(
            cart.Value.Id,
            CommerceBaselineFixtures.Product1,
            CommerceBaselineFixtures.VendorProduct1,
            CommerceBaselineFixtures.CompanyA,
            CommerceBaselineFixtures.BranchA1,
            CommerceBaselineFixtures.PriceCustomer,
            quantity: 12,
            price: 1000,
            currency: "IRR",
            pricedAt: CommerceBaselineFixtures.ClockUtc,
            validFrom: CommerceBaselineFixtures.ClockUtc.AddDays(-1),
            validUntil: CommerceBaselineFixtures.ClockUtc.AddDays(1),
            productMinimum: 12,
            productMaximum: 0,
            packSize: 6,
            offerMinimum: 6);

        Assert.True(item.IsSuccess);
        Assert.Equal(12, item.Value.ProductMinimumQuantity);
        Assert.Equal(6, item.Value.OfferMinimumQuantity);
        Assert.Equal(6, item.Value.PackSize);
    }

    [Fact]
    public void Empty_cart_cannot_checkout()
    {
        Result<Cart> cart = Cart.Create(
            CommerceBaselineFixtures.UserA,
            CommerceBaselineFixtures.CustomerA,
            CommerceBaselineFixtures.Store1,
            CommerceBaselineFixtures.ClockUtc);

        Result valid = CartPricing.ValidateItems(cart.Value.Items.ToArray(), CommerceBaselineFixtures.ClockUtc);

        Assert.True(valid.IsFailure);
        Assert.Equal(CartErrors.Empty.Code, valid.Error.Code);
    }

    [Fact]
    public void Expired_quote_is_rejected_at_the_fixed_clock()
    {
        Result<Cart> cart = Cart.Create(
            CommerceBaselineFixtures.UserA,
            CommerceBaselineFixtures.CustomerA,
            CommerceBaselineFixtures.Store1,
            CommerceBaselineFixtures.ClockUtc);
        CartItem item = CartItem.Create(
            cart.Value.Id,
            CommerceBaselineFixtures.Product1,
            CommerceBaselineFixtures.VendorProduct1,
            CommerceBaselineFixtures.CompanyA,
            CommerceBaselineFixtures.BranchA1,
            CommerceBaselineFixtures.PriceCustomer,
            12,
            1000,
            "IRR",
            CommerceBaselineFixtures.ClockUtc.AddDays(-2),
            CommerceBaselineFixtures.ClockUtc.AddDays(-3),
            CommerceBaselineFixtures.ClockUtc.AddDays(-1),
            12,
            0,
            6,
            12).Value;
        cart.Value.AddItem(item);

        Result valid = CartPricing.ValidateItems([item], CommerceBaselineFixtures.ClockUtc);

        Assert.True(valid.IsFailure);
        Assert.Equal(CartErrors.PriceExpired.Code, valid.Error.Code);
    }

    private static CatalogDiscountFacts Facts(int productMin, int pack, int carton) =>
        new(
            CommerceBaselineFixtures.Product1,
            "P1",
            "SKU1",
            "piece",
            productMin,
            0,
            pack,
            carton,
            10m,
            [],
            null,
            null);

    private static VerifiedQuote Quote(int offerMin) =>
        new(
            CommerceBaselineFixtures.VendorProduct1,
            CommerceBaselineFixtures.Product1,
            CommerceBaselineFixtures.CompanyA,
            CommerceBaselineFixtures.BranchA1,
            CommerceBaselineFixtures.PriceCustomer,
            1000m,
            0m,
            "vendor_price",
            "vendor-price:baseline",
            "CompanyA",
            "IRR",
            CommerceBaselineFixtures.ClockUtc,
            CommerceBaselineFixtures.ClockUtc.AddDays(-1),
            CommerceBaselineFixtures.ClockUtc.AddDays(1),
            offerMin,
            null,
            null);
}
