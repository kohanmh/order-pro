using System.Text.Json;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;

namespace OrderPro.Modules.Catalog.ContractTests;

public sealed class SearchProductsResponseTests
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Search_item_keeps_existing_fields_and_adds_nullable_image_path()
    {
        var productId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var vendorId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var withImage = new ProductResponse(
            productId,
            "Milk",
            "SKU-1",
            "123",
            vendorId,
            "Vendor",
            "/files/products/milk.png");
        var withoutImage = new ProductResponse(
            productId,
            "Milk",
            "SKU-1",
            "123",
            vendorId,
            "Vendor");

        using var withDocument = JsonDocument.Parse(
            JsonSerializer.Serialize(withImage, SerializerOptions));
        using var withoutDocument = JsonDocument.Parse(
            JsonSerializer.Serialize(withoutImage, SerializerOptions));

        JsonElement withRoot = withDocument.RootElement;
        Assert.Equal(productId.ToString(), withRoot.GetProperty("id").GetString());
        Assert.Equal("Milk", withRoot.GetProperty("name").GetString());
        Assert.Equal("SKU-1", withRoot.GetProperty("sku").GetString());
        Assert.Equal("123", withRoot.GetProperty("barcode").GetString());
        Assert.Equal(vendorId.ToString(), withRoot.GetProperty("vendorId").GetString());
        Assert.Equal("Vendor", withRoot.GetProperty("vendorName").GetString());
        Assert.Equal("/files/products/milk.png", withRoot.GetProperty("imagePath").GetString());

        JsonElement withoutRoot = withoutDocument.RootElement;
        Assert.True(withoutRoot.TryGetProperty("imagePath", out JsonElement imagePath));
        Assert.Equal(JsonValueKind.Null, imagePath.ValueKind);
    }

    [Fact]
    public void Search_page_keeps_cursor_fields()
    {
        var page = new SearchProductsResponse(
            [new ProductResponse(Guid.NewGuid(), "Milk", ImagePath: null)],
            "cursor-1",
            true);

        using var document = JsonDocument.Parse(JsonSerializer.Serialize(page, SerializerOptions));
        JsonElement root = document.RootElement;

        Assert.Equal("cursor-1", root.GetProperty("nextCursor").GetString());
        Assert.True(root.GetProperty("hasNextPage").GetBoolean());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("items")[0].GetProperty("imagePath").ValueKind);
    }
}
