using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Pricing;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Tools;

public sealed class AssistantOfferMergerTests
{
    [Fact]
    public void Merge_copies_sell_price_from_product_offers()
    {
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var vendorProductId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        AssistantProductHit[] products =
        [
            new(productId, "روغن کیمبال", "کیمبال", null, true)
        ];

        IReadOnlyList<AssistantProductHit> merged = AssistantPricingQueries.Merge(
            products,
            [
                new PricingResolvedProductOffer(
                    productId,
                    1,
                    Offer(productId, vendorProductId, Guid.NewGuid(), 215000m, "IRR"),
                    null)
            ]);

        Assert.Equal(215000m, merged[0].Price);
        Assert.Equal(215000m, merged[0].VendorPrice);
        Assert.Equal(vendorProductId, merged[0].VendorProductId);
        Assert.Equal("IRR", merged[0].Currency);
    }

    [Fact]
    public void Merge_keeps_catalog_row_when_offer_missing()
    {
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        AssistantProductHit[] products =
        [
            new(productId, "روغن کیمبال", "کیمبال", 1m, true)
        ];

        IReadOnlyList<AssistantProductHit> merged = AssistantPricingQueries.Merge(
            products,
            [new PricingResolvedProductOffer(productId, 1, null, "NoOffer")]);

        Assert.Equal(1m, merged[0].Price);
        Assert.Equal("NoOffer", merged[0].SkipReason);
    }

    [Fact]
    public void WithSkipReason_stamps_failure_on_every_hit()
    {
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        AssistantProductHit[] products =
        [
            new(productId, "روغن کیمبال", "کیمبال", null, true)
        ];

        IReadOnlyList<AssistantProductHit> marked =
            AssistantPricingQueries.WithSkipReason(products, "pricing_unavailable");

        Assert.Equal("pricing_unavailable", marked[0].SkipReason);
        Assert.Null(marked[0].Price);
    }

    private static PricingVerifiedOffer Offer(
        Guid productId,
        Guid vendorProductId,
        Guid vendorBranchId,
        decimal sellPrice,
        string currency) =>
        new(
            vendorProductId,
            productId,
            Guid.NewGuid(),
            vendorBranchId,
            Guid.NewGuid(),
            sellPrice,
            0m,
            "test",
            "test",
            "vendor",
            currency,
            DateTime.UtcNow,
            DateTime.UtcNow,
            null,
            null,
            null,
            null);
}
