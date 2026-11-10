using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartStock
{
    public static Result Require(Result<decimal> available, int quantity)
    {
        if (available.IsFailure)
        {
            return Result.Failure(available.Error);
        }

        return available.Value < quantity
            ? Result.Failure(CartErrors.InsufficientStock)
            : Result.Success();
    }
}
