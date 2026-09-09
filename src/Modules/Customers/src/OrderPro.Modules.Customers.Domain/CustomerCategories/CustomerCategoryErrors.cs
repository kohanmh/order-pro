using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.CustomerCategories;

public static class CustomerCategoryErrors
{
    public static Error NotFound(Guid categoryId) =>
        Error.NotFound("CustomerCategories.NotFound", $"The category with the identifier {categoryId} was not found");
}
