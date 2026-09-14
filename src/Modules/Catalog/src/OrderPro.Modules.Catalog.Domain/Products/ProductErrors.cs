using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Domain.Products;

public static class ProductErrors
{
    public static Error NotFound(Guid productId) =>
        Error.NotFound("Products.NotFound", $"The product with the identifier {productId} was not found");

    public static readonly Error InvalidMinimumQuantity =
        Error.Problem("Products.InvalidMinimumQuantity", "Minimum order quantity must be at least 1");

    public static readonly Error InvalidMaximumQuantity =
        Error.Problem("Products.InvalidMaximumQuantity", "Maximum order quantity cannot be negative");

    public static readonly Error InvalidPackSize =
        Error.Problem("Products.InvalidPackSize", "Pack size must be at least 1");

    public static readonly Error InvalidPiecesPerCarton =
        Error.Problem("Products.InvalidPiecesPerCarton", "Pieces per carton cannot be negative");

    public static readonly Error InvalidBasePrice =
        Error.Problem("Products.InvalidBasePrice", "Base price cannot be negative");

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
}
