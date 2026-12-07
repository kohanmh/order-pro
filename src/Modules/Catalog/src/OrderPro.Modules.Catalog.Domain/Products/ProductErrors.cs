
using OrderPro.Modules.Catalog.Domain.Categories;
namespace OrderPro.Modules.Catalog.Domain.Products;

public static class ProductErrors
{
    public static Error NotFound(Guid productId) =>
        Error.NotFound("Products.NotFound", $"The product with the identifier {productId} was not found");

    public static Error AlreadyExists(Guid productId) =>
        Error.Conflict(
            "Products.AlreadyExists",
            $"The product with the identifier {productId} already exists");

    public static readonly Error InvalidMinimumQuantity =
        Error.Problem("Products.InvalidMinimumQuantity", "Minimum order quantity must be at least 1");

    public static readonly Error InvalidMaximumQuantity =
        Error.Problem("Products.InvalidMaximumQuantity", "Maximum order quantity cannot be negative");

    public static readonly Error InvalidPackSize =
        Error.Problem("Products.InvalidPackSize", "Pack size must be at least 1");
    public static readonly Error InvalidCursor =
        Error.Problem("Products.InvalidCursor", "Cursor value is invalid.");

    public static readonly Error InvalidPiecesPerCarton =
        Error.Problem("Products.InvalidPiecesPerCarton", "Pieces per carton cannot be negative");

    public static readonly Error InvalidBasePrice =
        Error.Problem("Products.InvalidBasePrice", "Base price cannot be negative");

    public static readonly Error BasePriceTooLarge =
        Error.Problem("Products.BasePriceTooLarge", "Base price cannot exceed 9999999999999.99");

    public static readonly Error MaximumBelowMinimum =
        Error.Problem("Products.MaximumBelowMinimum", "Maximum order quantity cannot be below minimum quantity");

    public static readonly Error NoPackMultipleInRange =
        Error.Problem("Products.NoPackMultipleInRange", "No pack multiple exists inside the configured order range");

    public static readonly Error ActiveProductRequiresCategory =
        Error.Problem("Products.ActiveProductRequiresCategory", "An active product requires at least one category");

    public static readonly Error UnsupportedMaintenanceAction =
        Error.Problem("Products.UnsupportedMaintenanceAction", "Unsupported category maintenance action");

    public static readonly Error AssignCategoryRequired =
        Error.Problem("Products.AssignCategoryRequired", "Assign action requires a category");

    public static readonly Error AssignAndDeactivateExclusive =
        Error.Problem("Products.AssignAndDeactivateExclusive", "Assign and deactivate are mutually exclusive");

    public static readonly Error SlugAlreadyExists =
        Error.Conflict("Products.SlugAlreadyExists", "Product slug already exists");

    public static readonly Error SkuAlreadyExists =
        Error.Conflict("Products.SkuAlreadyExists", "Product SKU already exists");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Products.ConcurrencyConflict", "Product changed since it was loaded");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Products.InvalidRowVersion", "Invalid row version");

    public static readonly Error VendorChangeNotAllowed =
        Error.Conflict("Products.VendorChangeNotAllowed", "Product vendor cannot be changed");

    public static readonly Error InvalidVendorId =
        Error.Problem("Products.InvalidVendorId", "Product vendor id cannot be empty");

    public static readonly Error VendorRequired =
        Error.Problem("Products.VendorRequired", "Product vendor is required");

    public static readonly Error VendorUnavailable =
        Error.Problem("Products.VendorUnavailable", "Product vendor does not exist or is inactive");

    public static readonly Error InvalidUnit =
        Error.Problem("Products.InvalidUnit", "Invalid product unit");

    public static readonly Error InvalidSortField =
        Error.Problem("Products.InvalidSortField", "Invalid product sort field");

    public static readonly Error InvalidSortDirection =
        Error.Problem("Products.InvalidSortDirection", "Sort direction must be asc or desc");

    public static readonly Error InvalidProductIds =
        Error.Problem("Products.InvalidProductIds", "Product id list is invalid");

    public static readonly Error InvalidProductId =
        Error.Problem("Products.InvalidProductId", "Product id is required");

    public static readonly Error BarcodeRequired =
        Error.Problem("Products.BarcodeRequired", "Barcode is required");

    public static readonly Error BarcodeNotFound =
        Error.NotFound("Products.NotFound", "The product with the given barcode was not found");

    public static readonly Error Inactive =
        Error.NotFound("Products.Inactive", "The product with the given barcode is inactive");

    public static readonly Error CategoryNotPermitted =
        Error.Problem("Products.CategoryNotPermitted", "The user is not allowed to order this product category");

    public static readonly Error CategoryAccessUnavailable =
        Error.Problem("Products.CategoryAccessUnavailable", "Product category access could not be loaded");

    public static readonly Error MaintenanceSnapshotChanged =
        Error.Conflict("Products.MaintenanceSnapshotChanged", "Product category maintenance snapshot changed");

    public static readonly Error AssignCategoryNotFound =
        Error.NotFound("Products.AssignCategoryNotFound", "Assign category was not found");

    public static Error ImportRejected(string report) =>
        Error.Problem("Products.ImportRejected", report);

    public static readonly Error EmptySelection =
        Error.Problem("Products.EmptySelection", "Select at least one product");

    public static readonly Error CategoryMembershipEmptySelection =
        Error.Problem("Products.CategoryMembershipEmptySelection", "Select at least one product category");

    public static readonly Error CategoryMembershipIdRequired =
        Error.Problem("Products.CategoryMembershipIdRequired", "Product category id is required");

    public static readonly Error CategoryMembershipProductRequired =
        Error.Problem("Products.CategoryMembershipProductRequired", "Product id is required");

    public static readonly Error CategoryMembershipCategoryRequired =
        Error.Problem("Products.CategoryMembershipCategoryRequired", "Category id is required");

    public static readonly Error CategoryMembershipAlreadyExists =
        Error.Conflict("Products.CategoryMembershipAlreadyExists", "Product category link already exists");

    public static readonly Error CategoryMembershipProductNotFound =
        Error.NotFound("Products.CategoryMembershipProductNotFound", "Product was not found for category link");

    public static readonly Error CategoryMembershipCategoryNotFound =
        Error.NotFound("Products.CategoryMembershipCategoryNotFound", "Category was not found for product link");

    public static readonly Error ContextRequired =
        Error.Problem(
            "Products.ContextRequired",
            "customerId and storeId are required for storefront product detail");

    public static Error CustomerNotFound(Guid customerId) =>
        Error.NotFound(
            "Products.CustomerNotFound",
            $"The customer with the identifier {customerId} was not found");

    public static readonly Error StoreNotAllowed =
        Error.Problem(
            "Products.StoreNotAllowed",
            "The store is not an active store of the customer");

    public static readonly Error StoreUnavailable =
        Error.Problem("Products.StoreUnavailable", "Active customer store is required for storefront catalog");

    public static readonly Error AudienceUnavailable =
        Error.Problem("Products.AudienceUnavailable", "Product audience could not be resolved");

    public static readonly Error VendorCatalogUnavailable =
        Error.Problem("Products.VendorCatalogUnavailable", "Vendor product catalog could not be resolved");

    public static readonly Error VisitorSalesScopeUnavailable =
        Error.Problem("Products.VisitorSalesScopeUnavailable", "Visitor sales restrictions could not be resolved");
}
