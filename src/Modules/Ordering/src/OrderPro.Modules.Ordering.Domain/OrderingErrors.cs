using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain;

public static class OrderingErrors
{
    public static readonly Error ActorRequired =
        Error.Failure("Ordering.ActorRequired", "A unique subject claim is required.");

    public static readonly Error BearerRequired =
        Error.Failure("Ordering.BearerRequired", "Bearer token is required.");

    public static readonly Error IdempotencyKeyRequired =
        Error.Problem("Ordering.IdempotencyKeyRequired", "Idempotency key is invalid.");

    public static readonly Error IdempotencyKeyTooLong =
        Error.Problem("Ordering.IdempotencyKeyTooLong", "Scoped idempotency key is too long.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Ordering.IdempotencyConflict", "idempotency_conflict");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Ordering.InvalidRowVersion", "Row version is invalid.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Ordering.ConcurrencyConflict", "Row version changed.");

    public static readonly Error Conflict =
        Error.Conflict("Ordering.Conflict", "The operation could not be saved.");

    public static readonly Error DiscountQuoteFailed =
        Error.Problem("Ordering.DiscountQuoteFailed", "discount_quote_failed");

    public static readonly Error DiscountReservationFailed =
        Error.Problem("Ordering.DiscountReservationFailed", "discount_reservation_failed");

    public static readonly Error DiscountReleaseFailed =
        Error.Problem("Ordering.DiscountReleaseFailed", "discount_release_failed");

    public static readonly Error DiscountCommitFailed =
        Error.Problem("Ordering.DiscountCommitFailed", "discount_commit_failed");

    public static readonly Error PricingQuoteFailed =
        Error.Problem("Ordering.PricingQuoteFailed", "pricing_quote_failed");

    public static readonly Error ProductOfferResolutionFailed =
        Error.Problem("Ordering.ProductOfferResolutionFailed", "product_offer_resolution_failed");

    public static readonly Error CatalogFactsFailed =
        Error.Problem("Ordering.CatalogFactsFailed", "catalog_discount_facts_failed");

    public static readonly Error CustomerFactsFailed =
        Error.Problem("Ordering.CustomerFactsFailed", "customer_discount_facts_failed");

    public static readonly Error CatalogStoreRequired =
        Error.Problem("Ordering.CatalogStoreRequired", "catalog_store_context_required");

    public static readonly Error PaymentMethodRequired =
        Error.Problem("Ordering.PaymentMethodRequired", "payment_method_required");

    public static readonly Error PaymentMethodUnavailable =
        Error.Problem("Ordering.PaymentMethodUnavailable", "payment_method_unavailable");

    public static readonly Error DeliveryMethodRequired =
        Error.Problem("Ordering.DeliveryMethodRequired", "delivery_method_required");

    public static readonly Error DeliveryMethodUnavailable =
        Error.Problem("Ordering.DeliveryMethodUnavailable", "delivery_method_unavailable");

    public static readonly Error PaymentNotAllowedForProducts =
        Error.Problem("Ordering.PaymentNotAllowedForProducts", "payment_method_not_allowed_for_products");

    public static readonly Error DeliveryNotAllowedForProducts =
        Error.Problem("Ordering.DeliveryNotAllowedForProducts", "delivery_method_not_allowed_for_products");

    public static readonly Error PaymentNotAllowedForStore =
        Error.Problem("Ordering.PaymentNotAllowedForStore", "payment_method_not_allowed_for_store");

    public static readonly Error DeliveryNotAllowedForStore =
        Error.Problem("Ordering.DeliveryNotAllowedForStore", "delivery_method_not_allowed_for_store");

    public static readonly Error PaymentNotSupportedByVendor =
        Error.Problem("Ordering.PaymentNotSupportedByVendor", "payment_method_not_supported_by_vendor");

    public static readonly Error DeliveryNotSupportedByVendor =
        Error.Problem("Ordering.DeliveryNotSupportedByVendor", "delivery_method_not_supported_by_vendor");

    public static readonly Error DiscountAllocationInvalid =
        Error.Problem("Ordering.DiscountAllocationInvalid", "discount_allocation_invalid");

    public static readonly Error DiscountTotalsMismatch =
        Error.Problem("Ordering.DiscountTotalsMismatch", "discount_quote_totals_mismatch");

    public static readonly Error CouponLimitReached =
        Error.Problem("Ordering.CouponLimitReached", "coupon_limit_reached");

    public static readonly Error CouponNotEligible =
        Error.Problem("Ordering.CouponNotEligible", "coupon_not_eligible");

    public static readonly Error CouponCodeInvalid =
        Error.Problem("Ordering.CouponCodeInvalid", "Coupon code is invalid.");

    public static readonly Error VendorInvalid =
        Error.Problem("Ordering.VendorInvalid", "Vendor identifier is invalid.");

    public static readonly Error ProductLinesInvalid =
        Error.Problem("Ordering.ProductLinesInvalid", "Product lines are invalid.");

    public static readonly Error ExternalCallFailed =
        Error.Problem("Ordering.ExternalCallFailed", "An upstream service call failed.");
}
