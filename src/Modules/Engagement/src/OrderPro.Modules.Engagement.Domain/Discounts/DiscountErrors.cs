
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
        Error.Problem("Discounts.InvalidTier", "قالب یا بازه تعداد پله تخفیف نامعتبر است");

    public static readonly Error InvalidUsageSource =
        Error.Problem("Discounts.InvalidUsageSource", "Exactly one discount source is required");

    public static readonly Error InvalidUsageAmount =
        Error.Problem("Discounts.InvalidUsageAmount", "Discount usage amount is invalid");

    public static readonly Error InvalidLines =
        Error.Problem("Discounts.InvalidLines", "Discount lines are invalid");

    public static readonly Error InvalidPreview =
        Error.Problem("Discounts.InvalidPreview", "Product preview input is invalid");

    public static readonly Error StoreScopeRequired =
        Error.Problem("Discounts.StoreScopeRequired", "Customer and store scope are required");

    public static readonly Error StoreNotAllowed =
        Error.Forbidden("Discounts.StoreNotAllowed", "Store is not accessible for this customer");

    public static readonly Error CustomerNotFound =
        Error.NotFound("Discounts.CustomerNotFound", "Customer was not found");

    public static readonly Error AudienceUnavailable =
        Error.Problem("Discounts.AudienceUnavailable", "Discount audience could not be resolved");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Discounts.CodeAlreadyExists", "Discount code already exists");

    public static readonly Error StorageSchemaOutOfDate =
        Error.Failure("Discounts.StorageSchemaOutOfDate", "The discount database schema is out of date");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Discounts.ConcurrencyConflict", "Discount changed since it was loaded");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Discounts.InvalidRowVersion", "Invalid row version");

    public static readonly Error InvalidQuoteSize =
        Error.Problem("Discounts.InvalidQuoteSize", "Discount quote size is invalid");

    public static readonly Error InvalidTargeting =
        Error.Problem("Discounts.InvalidTargeting", "Discount target identifier is invalid");

    public static Error ProductNotFound(Guid productId) =>
        Error.Problem(
            "Discounts.ProductNotFound",
            $"کالای انتخاب شده در کاتالوگ یافت نشد ({productId}).");

    public static Error ProductVendorUnknown(Guid productId, string productName) =>
        Error.Problem(
            "Discounts.ProductVendorUnknown",
            string.IsNullOrWhiteSpace(productName)
                ? $"مالکیت شرکت پخش برای کالا ({productId}) در کاتالوگ مشخص نیست."
                : $"مالکیت شرکت پخش برای کالای «{productName}» در کاتالوگ مشخص نیست.");

    public static Error ProductVendorMismatch(Guid productId, string productName) =>
        Error.Problem(
            "Discounts.ProductVendorMismatch",
            string.IsNullOrWhiteSpace(productName)
                ? $"کالا ({productId}) با شرکت پخش هدف طرح سازگار نیست."
                : $"کالای «{productName}» با شرکت پخش هدف طرح سازگار نیست.");

    public static Error ComboProductsMustShareVendor(Guid productId, string productName) =>
        Error.Problem(
            "Discounts.ComboProductsMustShareVendor",
            string.IsNullOrWhiteSpace(productName)
                ? $"در طرح ترکیبی همه کالاها باید متعلق به یک شرکت پخش باشند. کالا ({productId}) با بقیه سازگار نیست."
                : $"در طرح ترکیبی همه کالاها باید متعلق به یک شرکت پخش باشند. کالای «{productName}» با بقیه سازگار نیست.");

    public static readonly Error InvalidAllocation =
        Error.Problem("Discounts.InvalidAllocation", "Discount allocation is invalid");

    public static Error UsageNotFound(Guid usageId) =>
        Error.NotFound("Discounts.UsageNotFound", $"The discount usage with the identifier {usageId} was not found");

    public static readonly Error AllocationConflict =
        Error.Conflict("Discounts.AllocationConflict", "Discount allocation conflicted with an existing ledger");

    public static readonly Error AllocationDoesNotReconcile =
        Error.Problem("Discounts.AllocationDoesNotReconcile", "Discount allocation does not reconcile");

    public static readonly Error UsageSourceMissing =
        Error.Problem("Discounts.UsageSourceMissing", "Discount usage source is missing");

    public static readonly Error OrderItemOrderMismatch =
        Error.Problem(
            "Discounts.OrderItemOrderMismatch",
            "One or more order items do not belong to the discount usage order");
}
