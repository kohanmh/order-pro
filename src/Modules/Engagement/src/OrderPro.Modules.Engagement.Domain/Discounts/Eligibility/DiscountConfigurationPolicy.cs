namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class DiscountConfigurationPolicy
{
    public static Result Validate(
        DiscountCategory category,
        Guid? paymentMethodId,
        int maximumDiscountedQuantity,
        int discountedQuantity = 0)
    {
        if (category == DiscountCategory.Payment && paymentMethodId is null
            || category != DiscountCategory.Payment && paymentMethodId is not null)
        {
            return Result.Failure(DiscountErrors.InvalidPaymentMethod);
        }

        if (category != DiscountCategory.Product && maximumDiscountedQuantity > 0)
        {
            return Result.Failure(DiscountErrors.QuantityCapacityProductOnly);
        }

        if (maximumDiscountedQuantity < 0
            || discountedQuantity < 0
            || maximumDiscountedQuantity > 0 && discountedQuantity > maximumDiscountedQuantity)
        {
            return Result.Failure(DiscountErrors.InvalidQuantityCapacity);
        }

        return Result.Success();
    }
}
