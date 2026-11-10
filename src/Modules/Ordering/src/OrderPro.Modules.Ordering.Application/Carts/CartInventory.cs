using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartInventory
{
    /// <summary>
    /// Maps inventory client Result to cart stock errors.
    /// Permission / transport failures keep their codes; zero vs short stock are distinct.
    /// </summary>
    public static Result EnsureAvailable(Result<decimal> available, decimal requiredQuantity)
    {
        if (available.IsFailure)
        {
            return Result.Failure(available.Error);
        }

        if (available.Value < requiredQuantity)
        {
            return Result.Failure(
                available.Value <= 0m
                    ? CartErrors.OutOfStock
                    : CartErrors.InsufficientStock);
        }

        return Result.Success();
    }
}
