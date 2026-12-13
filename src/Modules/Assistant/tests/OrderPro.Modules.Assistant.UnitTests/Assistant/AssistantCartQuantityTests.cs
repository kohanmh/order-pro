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
    [InlineData("carton", "Carton")]
    [InlineData("کارتن", "Carton")]
    [InlineData("باکس", "Box")]
    [InlineData("box", "Box")]
    [InlineData("بسته", "Package")]
    [InlineData("package", "Package")]
    [InlineData("piece", "Piece")]
    [InlineData("عدد", "Piece")]
    [InlineData("", "Piece")]
    public void TryParseUnit_distinguishes_box_package_and_carton(string raw, string expectedName)
    {
        Assert.True(AssistantCartQuantity.TryParseUnit(raw, out AssistantQuantityUnit unit));
        Assert.Equal(expectedName, unit.ToString());
    }

    [Fact]
    public void TryParseUnit_rejects_unknown_unit()
    {
        Assert.False(AssistantCartQuantity.TryParseUnit("bag", out _));
    }

    [Fact]
    public void ToBaseQuantity_rejects_carton_when_pieces_per_carton_invalid()
    {
        Assert.True(AssistantCartQuantity.ToBaseQuantity(1, AssistantQuantityUnit.Carton, piecesPerCarton: 1).IsFailure);
    }

    [Fact]
    public void ToBaseQuantity_box_requires_pieces_per_box_not_carton()
    {
        Result<int> withoutBox = AssistantCartQuantity.ToBaseQuantity(
            3,
            AssistantQuantityUnit.Box,
            piecesPerCarton: 24,
            piecesPerBox: 0,
            piecesPerPackage: 0);
        Result<int> withBox = AssistantCartQuantity.ToBaseQuantity(
            3,
            AssistantQuantityUnit.Box,
            piecesPerCarton: 24,
            piecesPerBox: 6,
            piecesPerPackage: 0);

        Assert.True(withoutBox.IsFailure);
        Assert.Equal("Assistant.PackagingAmbiguous", withoutBox.Error.Code);
        Assert.True(withBox.IsSuccess);
        Assert.Equal(18, withBox.Value);
    }

    [Fact]
    public void ToBaseQuantity_package_uses_pieces_per_package()
    {
        Result<int> result = AssistantCartQuantity.ToBaseQuantity(
            2,
            AssistantQuantityUnit.Package,
            piecesPerCarton: 12,
            piecesPerBox: 0,
            piecesPerPackage: 4);

        Assert.True(result.IsSuccess);
        Assert.Equal(8, result.Value);
    }

    [Fact]
    public void FirstValidOrderQuantity_uses_min_order_not_pack_alone()
    {
        Assert.Equal(12, AssistantCartQuantity.FirstValidOrderQuantity(minOrderQuantity: 10, packSize: 6));
        Assert.Equal(6, AssistantCartQuantity.FirstValidOrderQuantity(minOrderQuantity: 1, packSize: 6));
    }
}
