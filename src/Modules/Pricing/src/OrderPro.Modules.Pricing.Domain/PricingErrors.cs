
using OrderPro.Modules.Pricing.Domain.Vendors;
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

    public static readonly Error OrderableBranchVendorMappingMissing =
        Error.Problem(
            "Pricing.OrderableBranchVendorMappingMissing",
            "Orderable branches payload does not carry the owning vendor per branch");

    public static readonly Error VisitorSalesScopeUnavailable =
        Error.Problem("Pricing.VisitorSalesScopeUnavailable", "Visitor sales restrictions are unavailable");

    public static readonly Error VisitorProductAccessDenied =
        Error.Unauthorized("Pricing.VisitorProductAccessDenied", "Product is outside the visitor sales line");

    public static readonly Error VisitorBranchAccessDenied =
        Error.Unauthorized("Pricing.VisitorBranchAccessDenied", "Vendor branch is outside the visitor assignment");

    public static readonly Error PriceNotFound =
        Error.NotFound("Pricing.PriceNotFound", "No effective vendor price exists for the requested scope and instant");

    public static readonly Error BulkSizeInvalid =
        Error.Problem("Pricing.BulkSizeInvalid", "Bulk size must be 1..500");

    public static readonly Error AccessTokenRequired =
        Error.Problem("Pricing.AccessTokenRequired", "An access token is required to call Customers");

    public static readonly Error ProductOfferRequestInvalid =
        Error.Problem("Pricing.ProductOfferRequestInvalid", "Product offer request is invalid");

    public static readonly Error FileRequired =
        Error.Problem("Pricing.FileRequired", "An image file is required");

    public static readonly Error FileTooLarge =
        Error.Problem("Pricing.FileTooLarge", "The image exceeds the allowed size");

    public static readonly Error FileTypeNotAllowed =
        Error.Problem("Pricing.FileTypeNotAllowed", "The image type is not allowed");

    public static readonly Error InvalidUploadGroup =
        Error.Problem("Pricing.InvalidUploadGroup", "The upload group is not allowed");

    public static readonly Error TempFileRequired =
        Error.Problem("Pricing.TempFileRequired", "Only files in the temp folder can be deleted");

    public static readonly Error TempFileNotFound =
        Error.NotFound("Pricing.TempFileNotFound", "The temp file was not found");
}
