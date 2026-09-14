using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class DiscountErrors
{
    public static Error NotFound(Guid discountId) =>
        Error.NotFound("Discounts.NotFound", $"The discount with the identifier {discountId} was not found");

    public static readonly Error InvalidScheme =
        Error.Problem("Discounts.InvalidScheme", "Discount scheme is invalid");

    public static readonly Error InvalidText =
        Error.Problem("Discounts.InvalidText", "Required text is invalid");

    public static readonly Error InvalidQuantityCapacity =
        Error.Problem("Discounts.InvalidQuantityCapacity", "Discount quantity capacity is invalid");

    public static readonly Error CapacityExhausted =
        Error.Problem("Discounts.CapacityExhausted", "discount_capacity_exhausted");

    public static readonly Error ReservationInvalid =
        Error.Problem("Discounts.ReservationInvalid", "discount_reservation_invalid");

    public static readonly Error InvalidPaymentMethod =
        Error.Problem("Discounts.InvalidPaymentMethod", "Payment method is valid only and required for payment discounts");

    public static readonly Error QuantityCapacityProductOnly =
        Error.Problem("Discounts.QuantityCapacityProductOnly", "Discount quantity capacity is valid only for product discounts");

    public static readonly Error InvalidTier =
        Error.Problem("Discounts.InvalidTier", "Discount tier is invalid");

    public static readonly Error InvalidUsageSource =
        Error.Problem("Discounts.InvalidUsageSource", "Exactly one discount source is required");

    public static readonly Error InvalidUsageAmount =
        Error.Problem("Discounts.InvalidUsageAmount", "Discount usage amount is invalid");

    public static readonly Error InvalidLines =
        Error.Problem("Discounts.InvalidLines", "Discount lines are invalid");

    public static readonly Error InvalidPreview =
        Error.Problem("Discounts.InvalidPreview", "Product preview input is invalid");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Discounts.CodeAlreadyExists", "Discount code already exists");
}
