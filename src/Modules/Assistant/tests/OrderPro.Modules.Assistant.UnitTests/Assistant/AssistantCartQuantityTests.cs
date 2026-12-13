using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Assistant;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantCartQuantityTests
{
    [Fact]
    public void ToBaseQuantity_carton_uses_pieces_per_carton()
    {
        Result<int> oil = AssistantCartQuantity.ToBaseQuantity(1, AssistantQuantityUnit.Carton, piecesPerCarton: 12);
        Result<int> powder = AssistantCartQuantity.ToBaseQuantity(1, AssistantQuantityUnit.Carton, piecesPerCarton: 4);

        Assert.True(oil.IsSuccess);
        Assert.True(powder.IsSuccess);
        Assert.Equal(12, oil.Value);
        Assert.Equal(4, powder.Value);
    }

    [Fact]
    public void ToBaseQuantity_piece_keeps_legacy_base_units()
    {
        Result<int> result = AssistantCartQuantity.ToBaseQuantity(2, AssistantQuantityUnit.Piece, piecesPerCarton: 12);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value);
    }

    [Fact]
    public void ToBaseQuantity_rejects_zero_and_missing_packaging()
    {
        Assert.True(AssistantCartQuantity.ToBaseQuantity(0, AssistantQuantityUnit.Piece, 12).IsFailure);
        Assert.True(AssistantCartQuantity.ToBaseQuantity(1, AssistantQuantityUnit.Carton, 0).IsFailure);
    }

    [Fact]
    public void EnsurePackCompatible_rejects_step_mismatch_without_rounding()
    {
        Assert.True(AssistantCartQuantity.EnsurePackCompatible(12, 5).IsFailure);
        Assert.True(AssistantCartQuantity.EnsurePackCompatible(12, 6).IsSuccess);
    }

    [Theory]
    [InlineData("carton", true)]
    [InlineData("کارتن", true)]
    [InlineData("باکس", true)]
    [InlineData("box", true)]
    [InlineData("piece", true)]
    [InlineData("عدد", true)]
    [InlineData("", true)]
    [InlineData("bag", false)]
    public void TryParseUnit_accepts_piece_carton_and_box(string raw, bool expected)
    {
        Assert.Equal(expected, AssistantCartQuantity.TryParseUnit(raw, out _));
    }

    [Fact]
    public void ToBaseQuantity_rejects_carton_when_pieces_per_carton_invalid()
    {
        Assert.True(AssistantCartQuantity.ToBaseQuantity(1, AssistantQuantityUnit.Carton, piecesPerCarton: 1).IsFailure);
    }

    [Fact]
    public void FirstValidOrderQuantity_uses_min_order_not_pack_alone()
    {
        Assert.Equal(12, AssistantCartQuantity.FirstValidOrderQuantity(minOrderQuantity: 10, packSize: 6));
        Assert.Equal(6, AssistantCartQuantity.FirstValidOrderQuantity(minOrderQuantity: 1, packSize: 6));
    }
}
