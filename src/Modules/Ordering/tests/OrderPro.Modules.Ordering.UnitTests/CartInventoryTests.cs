using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class CartInventoryTests
{
    [Fact]
    public void Zero_available_is_insufficient_stock()
    {
        Result result = CartInventory.EnsureAvailable(0m, requiredQuantity: 1);

        Assert.True(result.IsFailure);
        Assert.Equal(CartErrors.InsufficientStock.Code, result.Error.Code);
        Assert.Equal(ErrorType.Problem, result.Error.Type);
    }

    [Fact]
    public void Short_available_is_insufficient_stock()
    {
        Result result = CartInventory.EnsureAvailable(2m, requiredQuantity: 5);

        Assert.True(result.IsFailure);
        Assert.Equal(CartErrors.InsufficientStock.Code, result.Error.Code);
    }

    [Fact]
    public void Enough_available_succeeds()
    {
        Result result = CartInventory.EnsureAvailable(5m, requiredQuantity: 5);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Forbidden_from_client_is_preserved()
    {
        Result result = CartInventory.EnsureAvailable(
            Result.Failure<decimal>(CartErrors.InventoryForbidden),
            requiredQuantity: 1);

        Assert.True(result.IsFailure);
        Assert.Equal(CartErrors.InventoryForbidden.Code, result.Error.Code);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }

    [Fact]
    public void Unavailable_from_client_is_preserved()
    {
        Result result = CartInventory.EnsureAvailable(
            Result.Failure<decimal>(CartErrors.InventoryUnavailable),
            requiredQuantity: 1);

        Assert.True(result.IsFailure);
        Assert.Equal(CartErrors.InventoryUnavailable.Code, result.Error.Code);
    }
}
