using System.Text.Json;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.CreateDiscount;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.UpdateDiscount;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscount;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;

namespace OrderPro.Modules.Engagement.ContractTests;

public sealed class DiscountImageContractTests
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Create_command_omitted_image_path_deserializes_as_null()
    {
        const string json = """
            {
              "name": "طرح",
              "code": "A1",
              "category": "Cart",
              "valueKind": "Percent",
              "value": 5,
              "minimumCartAmount": 0,
              "maximumDiscountAmount": 0,
              "minimumQuantity": 0,
              "isExclusive": false,
              "requiresCode": false,
              "priority": 1,
              "usageLimit": 0,
              "maximumDiscountedQuantity": 0,
              "quantityUnit": "Piece",
              "isActive": true,
              "idempotencyKey": "k1"
            }
            """;

        CreateDiscountCommand? command = JsonSerializer.Deserialize<CreateDiscountCommand>(json, WebJson);
        Assert.NotNull(command);
        Assert.Null(command.ImagePath);
    }

    [Fact]
    public void Update_command_distinguishes_clear_replace_and_omit()
    {
        const string omitJson = """
            {
              "id": "11111111-1111-1111-1111-111111111111",
              "name": "طرح",
              "code": "A1",
              "category": "Cart",
              "valueKind": "Percent",
              "value": 5,
              "minimumCartAmount": 0,
              "maximumDiscountAmount": 0,
              "minimumQuantity": 0,
              "isExclusive": false,
              "requiresCode": false,
              "priority": 1,
              "usageLimit": 0,
              "maximumDiscountedQuantity": 0,
              "quantityUnit": "Piece",
              "isActive": true,
              "idempotencyKey": "k1",
              "rowVersion": "AA=="
            }
            """;
        UpdateDiscountCommand? omitted = JsonSerializer.Deserialize<UpdateDiscountCommand>(omitJson, WebJson);
        Assert.NotNull(omitted);
        Assert.Null(omitted.ImagePath);
        Assert.False(omitted.ClearImage);

        const string clearJson = """
            {
              "id": "11111111-1111-1111-1111-111111111111",
              "name": "طرح",
              "code": "A1",
              "category": "Cart",
              "valueKind": "Percent",
              "value": 5,
              "minimumCartAmount": 0,
              "maximumDiscountAmount": 0,
              "minimumQuantity": 0,
              "isExclusive": false,
              "requiresCode": false,
              "priority": 1,
              "usageLimit": 0,
              "maximumDiscountedQuantity": 0,
              "quantityUnit": "Piece",
              "isActive": true,
              "idempotencyKey": "k1",
              "rowVersion": "AA==",
              "clearImage": true
            }
            """;
        UpdateDiscountCommand? cleared = JsonSerializer.Deserialize<UpdateDiscountCommand>(clearJson, WebJson);
        Assert.NotNull(cleared);
        Assert.True(cleared.ClearImage);
        Assert.Null(cleared.ImagePath);

        const string replaceJson = """
            {
              "id": "11111111-1111-1111-1111-111111111111",
              "name": "طرح",
              "code": "A1",
              "category": "Cart",
              "valueKind": "Percent",
              "value": 5,
              "minimumCartAmount": 0,
              "maximumDiscountAmount": 0,
              "minimumQuantity": 0,
              "isExclusive": false,
              "requiresCode": false,
              "priority": 1,
              "usageLimit": 0,
              "maximumDiscountedQuantity": 0,
              "quantityUnit": "Piece",
              "isActive": true,
              "idempotencyKey": "k1",
              "rowVersion": "AA==",
              "imagePath": "temp/abc.webp"
            }
            """;
        UpdateDiscountCommand? replaced = JsonSerializer.Deserialize<UpdateDiscountCommand>(replaceJson, WebJson);
        Assert.NotNull(replaced);
        Assert.Equal("temp/abc.webp", replaced.ImagePath);
        Assert.False(replaced.ClearImage);
    }

    [Fact]
    public void Admin_and_mobile_responses_expose_camel_case_image_path()
    {
        var admin = new GetAdminDiscountResponse(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            "طرح",
            "A1",
            "Cart",
            "Percent",
            5m,
            0m,
            0m,
            0,
            false,
            false,
            1,
            0,
            0,
            "Piece",
            null,
            null,
            null,
            true,
            "AA==",
            [],
            [],
            [],
            [],
            [],
            [],
            [],
            null,
            "https://cdn.example/discounts/a.webp");

        using var adminDoc = JsonDocument.Parse(JsonSerializer.Serialize(admin, WebJson));
        Assert.Equal(
            "https://cdn.example/discounts/a.webp",
            adminDoc.RootElement.GetProperty("imagePath").GetString());

        var mobile = new MobilePromotionResponse(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            "طرح",
            "Cart",
            "desc",
            null,
            false,
            null,
            "Percent",
            5m,
            5m,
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
            [],
            null);

        using var mobileDoc = JsonDocument.Parse(JsonSerializer.Serialize(mobile, WebJson));
        Assert.Equal(JsonValueKind.Null, mobileDoc.RootElement.GetProperty("imagePath").ValueKind);
    }
}
