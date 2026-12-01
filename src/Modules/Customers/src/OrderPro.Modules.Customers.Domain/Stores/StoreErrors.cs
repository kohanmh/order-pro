using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Stores;

public static class StoreErrors
{
    public static Error NotFound(Guid storeId) =>
        Error.NotFound("Stores.NotFound", $"The store with the identifier {storeId} was not found");

    public static readonly Error CustomerNotFound =
        Error.NotFound("Stores.CustomerNotFound", "Customer was not found");

    public static readonly Error CityNotFound =
        Error.NotFound("Stores.CityNotFound", "City was not found");

    public static readonly Error InvalidCategories =
        Error.Problem("Stores.InvalidCategories", "یک یا چند گروه فروشگاه معتبر نیستند");

    public static readonly Error CategoryNotAssigned =
        Error.NotFound("Stores.CategoryNotAssigned", "This category is not assigned to the store");

    public static readonly Error InvalidDiscountPercent =
        Error.Problem("Stores.InvalidDiscountPercent", "Discount percent must be between 0 and 100");

    public static readonly Error InvalidLatitude =
        Error.Problem("Stores.InvalidLatitude", "Latitude must be between -90 and 90");

    public static readonly Error InvalidLongitude =
        Error.Problem("Stores.InvalidLongitude", "Longitude must be between -180 and 180");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Stores.ConcurrencyConflict", "Store changed since it was loaded");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Stores.InvalidRowVersion", "Invalid row version");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Stores.CodeAlreadyExists", "Store code already exists for this customer");

    public static readonly Error VendorBranchMismatch =
        Error.Problem("Stores.VendorBranchMismatch", "Vendor branch must belong to the selected vendor");

    public static readonly Error VendorIdentifiersRequired =
        Error.Problem("Stores.VendorIdentifiersRequired", "Store, vendor and branch identifiers are required");

    public static readonly Error VendorBranchMappingNotFound =
        Error.NotFound("Stores.VendorBranchMappingNotFound", "Vendor branch mapping was not found for this store");

    public static readonly Error InvalidCursor =
        Error.Problem("Stores.InvalidCursor", "Cursor value is invalid.");

    public static readonly Error VendorBranchEmptySelection =
        Error.Problem("Stores.VendorBranchEmptySelection", "Select at least one store vendor branch");

    public static readonly Error VendorBranchAlreadyExists =
        Error.Conflict("Stores.VendorBranchAlreadyExists", "Store vendor branch mapping already exists");

    public static readonly Error VendorBranchDuplicate =
        Error.Problem("Stores.VendorBranchDuplicate", "این شعبه قبلاً برای این فروشگاه ثبت شده است.");

    public static readonly Error VendorAlreadyHasBranch =
        Error.Problem("Stores.VendorAlreadyHasBranch", "از هر شرکت پخش فقط یک شعبه برای فروشگاه قابل ثبت است.");

    public static readonly Error EmptySelection =
        Error.Problem("Stores.EmptySelection", "Select at least one store");

    public static readonly Error CodeRequired =
        Error.Problem("Stores.CodeRequired", "Store code is required");

    public static readonly Error VendorBranchAccessRequestDuplicate =
      Error.Problem("Stores.VendorBranchAccessRequestDuplicate", "قبلا برای این فروشگاه درخواست فعالسازی ثبت شده است .");

    public static readonly Error VendorNotFound =
       Error.NotFound("Pricing.VendorNotFound", "این شرکت پخش یافت نشد");

}
