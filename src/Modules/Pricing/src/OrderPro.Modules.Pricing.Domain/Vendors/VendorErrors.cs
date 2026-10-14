using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Domain.Vendors;

public static class VendorErrors
{
    public static Error NotFound(Guid vendorId) =>
        Error.NotFound("Vendors.NotFound", $"The vendor with the identifier {vendorId} was not found");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Vendors.CodeAlreadyExists", "Vendor code already exists");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Vendors.ConcurrencyConflict", "Vendor changed since it was loaded");

    public static readonly Error InvalidCursor =
        Error.Problem("Vendors.InvalidCursor", "Cursor value is invalid.");

    public static readonly Error InvalidImagePath =
        Error.Problem("Vendors.InvalidImagePath", "The image path is invalid");

    public static readonly Error ImageNotFound =
        Error.NotFound("Vendors.ImageNotFound", "The uploaded image was not found");
}
