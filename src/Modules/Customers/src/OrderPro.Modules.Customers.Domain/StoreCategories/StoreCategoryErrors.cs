using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.StoreCategories;

public static class StoreCategoryErrors
{
    public static Error NotFound(Guid categoryId) =>
            Error.NotFound(
                "StoreCategories.NotFound",
                $"The store category with the identifier {categoryId} was not found");

    public static Error NameIsRequired =>
        Error.Problem(
            "StoreCategories.NameIsRequired",
            "Category name is required");

    public static Error NameAlreadyExists(string name) =>
        Error.Conflict(
            "StoreCategories.NameAlreadyExists",
            $"The category name '{name}' is already in use");

    public static Error InvalidDiscountPercent =>
        Error.Problem(
            "StoreCategories.InvalidDiscountPercent",
            "Discount percent must be between 0 and 100");

    public static Error InvalidSortOrder =>
        Error.Problem(
            "StoreCategories.InvalidSortOrder",
            "Sort order must be zero or positive");

    public static Error DefaultCategoryAlreadyExists =>
        Error.Conflict(
            "StoreCategories.DefaultCategoryAlreadyExists",
            "A default category already exists. Please remove the existing default first");

    public static readonly Error InvalidCursor =
        Error.Problem("StoreCategories.InvalidCursor", "Cursor value is invalid.");
}
