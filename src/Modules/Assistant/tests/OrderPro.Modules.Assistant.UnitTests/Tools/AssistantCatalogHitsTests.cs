using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Infrastructure.Catalog;

namespace OrderPro.Modules.Assistant.UnitTests.Tools;

public sealed class AssistantCatalogHitsTests
{
    [Fact]
    public void Parse_search_payload_without_price_leaves_price_null()
    {
        const string json = """{"items":[{"id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","name":"روغن کیمبال"}]}""";

        IReadOnlyList<AssistantProductHit> hits = AssistantCatalogHits.Parse(json, 6);

        Assert.Single(hits);
        Assert.Equal("روغن کیمبال", hits[0].Name);
        Assert.Null(hits[0].Price);
    }

    [Fact]
    public void Parse_product_cards_reads_base_price_and_brand()
    {
        const string json = """
            {"items":[{"id":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","name":"روغن فامیلیا","basePrice":180000,"brand":{"name":"فامیلیا"},"inStock":true}]}
            """;

        IReadOnlyList<AssistantProductHit> hits = AssistantCatalogHits.Parse(json, 6);

        Assert.Equal(180000m, hits[0].Price);
        Assert.Equal("فامیلیا", hits[0].Brand);
    }

    [Fact]
    public void Parse_root_array_reads_by_ids_cards()
    {
        const string json = """
            [{"id":"cccccccc-cccc-cccc-cccc-cccccccccccc","name":"روغن بهار","basePrice":190000}]
            """;

        IReadOnlyList<AssistantProductHit> hits = AssistantCatalogHits.Parse(json, 6);

        Assert.Single(hits);
        Assert.Equal(190000m, hits[0].Price);
        Assert.Equal("روغن بهار", hits[0].Name);
    }

    [Fact]
    public void Parse_keeps_barcode_activity_stock_discount_and_tax()
    {
        const string json = """
            {"items":[{
              "id":"dddddddd-dddd-dddd-dddd-dddddddddddd",
              "name":"روغن",
              "price":1300000,
              "inStock":false,
              "isActive":false,
              "barcode":"6260000000011",
              "discountPercent":10,
              "taxPercent":7
            }]}
            """;

        IReadOnlyList<AssistantProductHit> hits = AssistantCatalogHits.Parse(json, 6);

        Assert.False(hits[0].InStock);
        Assert.False(hits[0].IsActive);
        Assert.Equal("6260000000011", hits[0].Barcode);
        Assert.Equal(10m, hits[0].DiscountPercent);
        Assert.Equal(7m, hits[0].TaxPercent);
    }
}
