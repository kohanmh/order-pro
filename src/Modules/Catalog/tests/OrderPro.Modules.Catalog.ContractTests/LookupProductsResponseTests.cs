using System.Text.Json;
using OrderPro.Modules.Catalog.Application.Products.Queries.LookupProducts;

namespace OrderPro.Modules.Catalog.ContractTests;

public sealed class LookupProductsResponseTests
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Lookup_item_keeps_existing_fields_and_adds_nullable_image_path()
    {
        var productId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var vendorId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var withImage = new ProductLookupResponse(
            productId,
            "Milk",
            "SKU-1",
            "123",
            1000m,
            "Piece",
            "عدد",
            vendorId,
            "Vendor",
            true,
            "/files/products/milk.png");
        var withoutImage = new ProductLookupResponse(
            productId,
            "Milk",
            "SKU-1",
            "123",
            1000m,
            "Piece",
            "عدد",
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
        Assert.Equal(1000m, withRoot.GetProperty("basePrice").GetDecimal());
        Assert.Equal("Piece", withRoot.GetProperty("unit").GetString());
        Assert.Equal("عدد", withRoot.GetProperty("displayUnit").GetString());
        Assert.Equal(vendorId.ToString(), withRoot.GetProperty("vendorId").GetString());
        Assert.Equal("Vendor", withRoot.GetProperty("vendorName").GetString());
        Assert.True(withRoot.GetProperty("isActive").GetBoolean());
        Assert.Equal("/files/products/milk.png", withRoot.GetProperty("imagePath").GetString());

        JsonElement withoutRoot = withoutDocument.RootElement;
        Assert.True(withoutRoot.TryGetProperty("imagePath", out JsonElement imagePath));
        Assert.Equal(JsonValueKind.Null, imagePath.ValueKind);
        Assert.Equal("Milk", withoutRoot.GetProperty("name").GetString());
        Assert.True(withoutRoot.GetProperty("isActive").GetBoolean());
    }
}
