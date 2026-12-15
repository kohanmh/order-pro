using System.Text.Json;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;

namespace OrderPro.Modules.Engagement.UnitTests.Promotions;

public sealed class MobilePromotionResponseTests
{
    private static readonly JsonSerializerOptions WebJson = JsonSerializerOptions.Web;

    [Fact]
    public void Contract_exposes_products_with_id_and_name_instead_of_product_ids()
    {
        string[] promotionProperties = typeof(MobilePromotionResponse)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();
        string[] productProperties = typeof(MobilePromotionProductResponse)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();

        Assert.Contains(nameof(MobilePromotionResponse.Products), promotionProperties);
        Assert.Contains(nameof(MobilePromotionResponse.ImagePath), promotionProperties);
        Assert.DoesNotContain("ProductIds", promotionProperties);
        Assert.Equal(["Id", "Name"], productProperties);
    }

    [Fact]
    public void Contract_serializes_optional_image_path_as_camel_case_null_when_absent()
    {
        var response = new MobilePromotionResponse(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            "طرح",
            "Volume",
            "desc",
            null,
            false,
            null,
            "Percent",
            0m,
            0m,
            0m,
            false,
            0m,
            0,
            0m,
            0,
            null,
            true,
            "auto",
            [],
            []);

        string json = JsonSerializer.Serialize(response, WebJson);
        using var document = JsonDocument.Parse(json);
        Assert.True(document.RootElement.TryGetProperty("imagePath", out JsonElement imagePath));
        Assert.Equal(JsonValueKind.Null, imagePath.ValueKind);
    }
}
