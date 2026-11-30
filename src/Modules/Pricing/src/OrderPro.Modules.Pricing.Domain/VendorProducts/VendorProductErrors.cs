
using OrderPro.Modules.Pricing.Domain.Vendors;
namespace OrderPro.Modules.Pricing.Domain.VendorProducts;

public static class VendorProductErrors
{
    public static Error NotFound(Guid vendorProductId) =>
        Error.NotFound("VendorProducts.NotFound", $"The vendor product with the identifier {vendorProductId} was not found");

    public static Error CatalogProductNotFound(Guid productId) =>
        Error.NotFound(
            "VendorProducts.CatalogProductNotFound",
            $"The catalog product with the identifier {productId} was not found");

    public static readonly Error ProductVendorMismatch =
        Error.Problem("VendorProducts.ProductVendorMismatch", "Product vendor does not match vendor branch");

    public static readonly Error IdentifiersRequired =
        Error.Problem("VendorProducts.IdentifiersRequired", "Vendor branch and product identifiers are required");

    public static readonly Error InvalidMinimumQuantity =
        Error.Problem("VendorProducts.InvalidMinimumQuantity", "Minimum quantity must be at least 1");

    public static readonly Error InvalidProductMinimum =
        Error.Problem("VendorProducts.InvalidProductMinimum", "Product minimum quantity must be at least 1");

    public static readonly Error InvalidPackSize =
        Error.Problem("VendorProducts.InvalidPackSize", "Pack size must be at least 1");

    public static readonly Error NoPackMultipleInRange =
        Error.Problem(
            "VendorProducts.NoPackMultipleInRange",
            "The vendor minimum leaves no valid pack multiple within the product maximum");

    public static readonly Error AlreadyExists =
        Error.Conflict("VendorProducts.AlreadyExists", "Vendor product already exists for this branch");

    public static readonly Error InvalidCursor =
        Error.Problem("VendorProducts.InvalidCursor", "Cursor value is invalid.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("VendorProducts.ConcurrencyConflict", "Vendor product changed since it was loaded");

    public static readonly Error EmptySelection =
        Error.Problem("VendorProducts.EmptySelection", "Select at least one vendor product");
}
