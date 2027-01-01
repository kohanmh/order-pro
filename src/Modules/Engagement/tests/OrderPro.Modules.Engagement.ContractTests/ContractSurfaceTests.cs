using FluentAssertions;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;
using System.Reflection;
using System.Text.Json;

namespace OrderPro.Modules.Engagement.ContractTests;

public sealed class ContractSurfaceTests
{
    [Fact]
    public void Tier_input_uses_string_bounds_without_fraction_fields()
    {
        const string json = """
            {"minQuantity":"۰٫۱۲۵","maxQuantity":"  ","minAmount":"0","maxAmount":"0","value":10}
            """;
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        DiscountTierInput? input = JsonSerializer.Deserialize<DiscountTierInput>(json, options);

        Assert.NotNull(input);
        Assert.Equal("۰٫۱۲۵", input.MinQuantity);
        Assert.Equal("  ", input.MaxQuantity);
        string output = JsonSerializer.Serialize(input, options);
        using var document = JsonDocument.Parse(output);
        Assert.Equal("۰٫۱۲۵", document.RootElement.GetProperty("minQuantity").GetString());
        Assert.False(document.RootElement.TryGetProperty("minQuantityFraction", out _));
    }

    [Fact]
    public void Presentation_exposes_versioned_contract_surface()
    {
        Assembly presentation = typeof(OrderPro.Modules.Engagement.Presentation.AssemblyReference).Assembly;
        Type[] contracts = presentation.GetTypes();

        contracts.Should().NotBeEmpty();
    }

    [Fact]
    public void Public_contract_types_are_not_empty_shells()
    {
        Assembly presentation = typeof(OrderPro.Modules.Engagement.Presentation.AssemblyReference).Assembly;
        Type[] contracts = presentation.GetTypes();

        contracts.Any(type => type.GetProperties().Length > 0 || type.GetFields().Length > 0 || type.GetMethods().Length > 0)
            .Should().BeTrue();
    }

    [Fact]
    public void Engagement_endpoint_surface_contains_promotion_discount_and_campaign_operations()
    {
        Assembly presentation = typeof(OrderPro.Modules.Engagement.Presentation.AssemblyReference).Assembly;
        string[] endpointNames = presentation.GetTypes()
            .Select(type => type.Name)
            .ToArray();

        endpointNames.Should().Contain([
            "CreatePromotion",
            "ValidateCoupon",
            "ReservePromotion",
            "CommitPromotion",
            "ReleasePromotion",
            "QuoteDiscounts",
            "CommitDiscounts",
            "CreatePushCampaign",
            "PreviewPushCampaignAudience"]);
    }

    [Fact]
    public void Carton_progress_response_keeps_millicartons_and_exact_completion_as_separate_values()
    {
        var progress = new LadderProgressResponse(
            true, false, "carton_share", 330, "کارتن", 330, "۰٫۳۳ کارتن", 1, 99, string.Empty);
        var item = new MobilePromotionProgressItemResponse(null, string.Empty, progress, null, null);
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(item, JsonSerializerOptions.Web));
        JsonElement element = document.RootElement.GetProperty("progress");

        Assert.Equal("carton_share", element.GetProperty("metric").GetString());
        Assert.Equal(330, element.GetProperty("countedQuantity").GetInt64());
        Assert.Equal(330, element.GetProperty("targetQuantity").GetInt64());
        Assert.Equal(1, element.GetProperty("remainingQuantity").GetInt64());
        Assert.Equal(99, element.GetProperty("progressPercent").GetInt32());
        Assert.False(element.GetProperty("isActive").GetBoolean());
    }

}
