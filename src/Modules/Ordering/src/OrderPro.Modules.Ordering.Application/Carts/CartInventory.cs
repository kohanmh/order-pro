using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartInventory
{
    /// <summary>
    /// Maps inventory client Result to cart stock errors.
    /// Permission / transport failures keep their Error (including Type); short/zero stock → InsufficientStock.
    /// </summary>
    public static Result EnsureAvailable(Result<decimal> available, decimal requiredQuantity)
    {
        if (available.IsFailure)
        {
            return Result.Failure(available.Error);
        }

        return available.Value < requiredQuantity
            ? Result.Failure(CartErrors.InsufficientStock)
            : Result.Success();
    }
}
