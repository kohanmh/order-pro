
using OrderPro.Modules.Pricing.Domain.Vendors;
namespace OrderPro.Modules.Pricing.Domain.VendorPrices;

public static class VendorPriceErrors
{
    public static Error NotFound(Guid vendorPriceId) =>
        Error.NotFound("VendorPrices.NotFound", $"The vendor price with the identifier {vendorPriceId} was not found");

    public static readonly Error VendorProductRequired =
        Error.Problem("VendorPrices.VendorProductRequired", "Vendor product identifier is required");

    public static readonly Error StoreRequiresCustomer =
        Error.Problem("VendorPrices.StoreRequiresCustomer", "A store-specific price must also identify its owning customer");

    public static readonly Error InvalidMinimumQuantity =
        Error.Problem("VendorPrices.InvalidMinimumQuantity", "Minimum quantity must be at least 1");

    public static readonly Error NegativePrice =
        Error.Problem("VendorPrices.NegativePrice", "Price cannot be negative");

    public static readonly Error NegativeUnitCost =
        Error.Problem("VendorPrices.NegativeUnitCost", "Unit cost cannot be negative");

    public static readonly Error MonetaryValueTooLarge =
        Error.Problem("VendorPrices.MonetaryValueTooLarge", "Monetary values must fit decimal(15,2)");

    public static readonly Error InvalidValidityWindow =
        Error.Problem("VendorPrices.InvalidValidityWindow", "Price validity must end after it starts");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("VendorPrices.ConcurrencyConflict", "Vendor price changed since it was loaded");

    public static readonly Error EmptySelection =
        Error.Problem("VendorPrices.EmptySelection", "Select at least one vendor price");

    public static readonly Error AlreadyExists =
        Error.Conflict("VendorPrices.AlreadyExists", "Vendor price already exists");
}
