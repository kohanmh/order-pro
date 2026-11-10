using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Infrastructure.Pricing;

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
        string offers = $$"""
            {"items":[{"productId":"{{productId}}","offer":{"sellPrice":215000,"vendorProductId":"{{vendorProductId}}","currency":"IRR"},"skipReason":null}]}
            """;

        IReadOnlyList<AssistantProductHit> merged = AssistantOfferMerger.Merge(products, offers);

        Assert.Equal(215000m, merged[0].Price);
        Assert.Equal(215000m, merged[0].VendorPrice);
        Assert.Equal(vendorProductId, merged[0].VendorProductId);
        Assert.Equal("IRR", merged[0].Currency);
    }

    [Fact]
    public void Merge_keeps_vendor_sell_price_when_final_price_differs()
    {
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        AssistantProductHit[] products =
        [
            new(productId, "روغن کیمبال", "کیمبال", 1300000m, true, DiscountPercent: 10m, TaxPercent: 7m)
        ];
        string offers =
            "{\"items\":[{\"productId\":\"" + productId + "\",\"offer\":{\"sellPrice\":1300000,\"price\":{\"finalPrice\":1170000}}}]}";

        IReadOnlyList<AssistantProductHit> merged = AssistantOfferMerger.Merge(products, offers);

        Assert.Equal(1170000m, merged[0].Price);
        Assert.Equal(1300000m, merged[0].VendorPrice);
        Assert.Equal(10m, merged[0].DiscountPercent);
        Assert.Equal(7m, merged[0].TaxPercent);
    }

    [Fact]
    public void Merge_keeps_catalog_row_when_offer_missing()
    {
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        AssistantProductHit[] products =
        [
            new(productId, "روغن کیمبال", "کیمبال", 1m, true)
        ];

        IReadOnlyList<AssistantProductHit> merged = AssistantOfferMerger.Merge(
            products,
            """{"items":[{"productId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","offer":null,"skipReason":"NoOffer"}]}""");

        Assert.Equal(1m, merged[0].Price);
        Assert.Equal("NoOffer", merged[0].SkipReason);
    }

    [Fact]
    public void WithSkipReason_stamps_http_failure_on_every_hit()
    {
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        AssistantProductHit[] products =
        [
            new(productId, "روغن کیمبال", "کیمبال", null, true)
        ];

        IReadOnlyList<AssistantProductHit> marked = AssistantOfferMerger.WithSkipReason(products, "pricing_http_401");

        Assert.Equal("pricing_http_401", marked[0].SkipReason);
        Assert.Null(marked[0].Price);
    }
}
