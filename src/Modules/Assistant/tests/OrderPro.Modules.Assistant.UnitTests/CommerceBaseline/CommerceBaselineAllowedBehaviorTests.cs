using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Assistant;

namespace OrderPro.Modules.Assistant.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineAllowedBehaviorTests
{
    [Fact]
    public void Assistant_rejects_quantity_6_when_catalog_min_is_12_and_pack_is_6()
    {
        Result bounds = AssistantCartQuantity.EnsureOrderQuantityBounds(6, 12, 0, 6);

        Assert.True(bounds.IsFailure);
        Assert.Equal("Assistant.BelowMinOrder", bounds.Error.Code);
        Assert.Contains("12", bounds.Error.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void Assistant_accepts_quantity_12_for_product1()
    {
        Assert.True(AssistantCartQuantity.EnsureOrderQuantityBounds(12, 12, 0, 6).IsSuccess);
        Assert.Equal(12, AssistantCartQuantity.FirstValidOrderQuantity(12, 6));
    }

    [Fact]
    public void Assistant_product2_quantity_12_is_valid_with_pack_1_even_though_carton_is_24()
    {
        Assert.True(AssistantCartQuantity.EnsurePackCompatible(12, 1).IsSuccess);
        Assert.True(AssistantCartQuantity.EnsureOrderQuantityBounds(12, 1, 0, 1).IsSuccess);
        Assert.True(AssistantCartQuantity.EnsurePackCompatible(12, 24).IsFailure);
    }
}
