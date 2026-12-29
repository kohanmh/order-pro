using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;

namespace OrderPro.Modules.Ordering.UnitTests.CommerceBaseline;

/// <summary>
/// Desired-rule diagnostics for known quantity and tax-boundary mismatches.
/// Failures here are the phase-1 gap report, not a license to freeze the mismatch.
/// </summary>
public sealed class CommerceBaselineDesiredRuleGapTests
{
    [Fact]
    public void Diagnostic_cart_minimum_must_keep_catalog_min_12_when_offer_min_is_6()
    {
        CatalogDiscountFacts facts = Facts();
        VerifiedQuote quote = Quote(offerMin: 6);

        int current = CartPricing.EffectiveMinimumQuantity(facts, quote);
        int desired = Math.Max(facts.MinOrderQuantity, quote.OfferMinimumQuantity ?? 0);

        Assert.Equal(12, desired);
        Assert.Equal(desired, current);
    }

    [Fact]
    public void Diagnostic_cart_rejects_quantity_6_when_catalog_min_is_12_and_pack_is_6()
    {
        Result accepted = CartPricing.ValidateQuantity(Facts(), Quote(offerMin: 6), 6);

        Assert.True(accepted.IsFailure);
    }

    [Fact]
    public void Diagnostic_cart_item_rejects_quantity_6_when_product_minimum_snapshot_is_12()
    {
        Result<CartItem> item = CartItem.Create(
            Guid.Parse("aaaaaaaa-0000-4000-8000-000000000001"),
            CommerceBaselineFixtures.Product1,
            CommerceBaselineFixtures.VendorProduct1,
            CommerceBaselineFixtures.CompanyA,
            CommerceBaselineFixtures.BranchA1,
            CommerceBaselineFixtures.PriceCustomer,
            quantity: 6,
            price: 1000,
            currency: "IRR",
            pricedAt: CommerceBaselineFixtures.ClockUtc,
            validFrom: CommerceBaselineFixtures.ClockUtc.AddDays(-1),
            validUntil: CommerceBaselineFixtures.ClockUtc.AddDays(1),
            productMinimum: 12,
            productMaximum: 0,
            packSize: 6,
            offerMinimum: 6);

        Assert.True(item.IsFailure);
    }

    [Fact]
    public void Diagnostic_add_rounding_must_not_keep_6_when_desired_first_valid_is_12()
    {
        int currentEffective = CartPricing.EffectiveMinimumQuantity(Facts(), Quote(offerMin: 6));
        Result<int> rounded = CartPricing.RoundToPack(Math.Max(6, currentEffective), 6);

        Assert.True(rounded.IsSuccess);
        Assert.Equal(12, rounded.Value);
    }

    private static CatalogDiscountFacts Facts() =>
        new(
            CommerceBaselineFixtures.Product1,
            "P1",
            "SKU1",
            "piece",
            CommerceBaselineFixtures.Product1MinOrder,
            0,
            CommerceBaselineFixtures.Product1Pack,
            CommerceBaselineFixtures.Product1Carton,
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
