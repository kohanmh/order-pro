using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Domain;

public static class PricingErrors
{
    public static readonly Error IdempotencyKeyRequired =
        Error.Problem("Pricing.IdempotencyKeyRequired", "Idempotency key is required");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Pricing.IdempotencyConflict", "Idempotency key belongs to another payload");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Pricing.InvalidRowVersion", "Invalid row version");

    public static readonly Error InvalidPricingScope =
        Error.Problem("Pricing.InvalidPricingScope", "Customer/store ownership rejected the pricing scope");

    public static readonly Error CustomerStoreAccessDenied =
        Error.Problem("Pricing.CustomerStoreAccessDenied", "Customer store access was denied");

    public static readonly Error PriceNotFound =
        Error.NotFound("Pricing.PriceNotFound", "No effective vendor price exists for the requested scope and instant");

    public static readonly Error BulkSizeInvalid =
        Error.Problem("Pricing.BulkSizeInvalid", "Bulk size must be 1..500");

    public static readonly Error AccessTokenRequired =
        Error.Problem("Pricing.AccessTokenRequired", "An access token is required to call Customers");

    public static readonly Error ProductOfferRequestInvalid =
        Error.Problem("Pricing.ProductOfferRequestInvalid", "Product offer request is invalid");
}
