
using OrderPro.Modules.Pricing.Domain.Vendors;
namespace OrderPro.Modules.Pricing.Domain.VendorBranches;

public static class VendorBranchErrors
{
    public static Error NotFound(Guid branchId) =>
        Error.NotFound("VendorBranches.NotFound", $"The vendor branch with the identifier {branchId} was not found");

    public static readonly Error VendorRequired =
        Error.Problem("VendorBranches.VendorRequired", "Vendor identifier is required");

    public static readonly Error VendorChangeNotAllowed =
        Error.Conflict("VendorBranches.VendorChangeNotAllowed", "Vendor branch owner cannot be changed");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("VendorBranches.CodeAlreadyExists", "Branch code already exists for this vendor");

    public static readonly Error RestrictionIdentifiersRequired =
        Error.Problem("VendorBranches.RestrictionIdentifiersRequired", "Branch method restriction identifiers are required");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("VendorBranches.ConcurrencyConflict", "Vendor branch changed since it was loaded");

    public static readonly Error InvalidCursor =
        Error.Problem("VendorBranches.InvalidCursor", "Cursor value is invalid.");
}
