using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Domain.Products;

public static class ProductCategoryGuard
{
    public static Result RequireCategoryWhenActive(bool isActive, int categoryCount)
    {
        if (isActive && categoryCount == 0)
        {
            return Result.Failure(ProductErrors.ActiveProductRequiresCategory);
        }

        return Result.Success();
    }

    public static bool WouldOrphan(
        IReadOnlyCollection<Guid> currentCategoryIds,
        IReadOnlySet<Guid> categoriesBeingRemoved) =>
        currentCategoryIds.Count > 0 && currentCategoryIds.All(categoriesBeingRemoved.Contains);

    public static Result ValidateMaintenanceAction(string action, Guid? categoryId)
    {
        if (action is not ("report" or "deactivate" or "assign"))
        {
            return Result.Failure(ProductErrors.UnsupportedMaintenanceAction);
        }

        if (action == "assign" && !categoryId.HasValue)
        {
            return Result.Failure(ProductErrors.AssignCategoryRequired);
        }

        if (action != "assign" && categoryId.HasValue)
        {
            return Result.Failure(ProductErrors.AssignAndDeactivateExclusive);
        }

        return Result.Success();
    }
}
