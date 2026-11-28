using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.CustomerCategories;

public static class CustomerCategoryErrors
{
    public static Error NotFound(Guid categoryId) =>
        Error.NotFound("CustomerCategories.NotFound", $"The category with the identifier {categoryId} was not found");

    public static Error SlugAlreadyExists(string slug) =>
        Error.Conflict("CustomerCategories.SlugAlreadyExists", $"The category with the slug '{slug}' already exists. Please choose a different slug.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("CustomerCategories.ConcurrencyConflict", "Customer category changed since it was loaded");

    public static readonly Error InvalidRowVersion =
        Error.Problem("CustomerCategories.InvalidRowVersion", "Invalid row version");
}
