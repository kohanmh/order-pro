using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Domain.Categories;

public static class CategoryErrors
{
    public static Error NotFound(Guid categoryId) =>
        Error.NotFound("Categories.NotFound", $"The category with the identifier {categoryId} was not found");

    public static readonly Error SelfParent =
        Error.Problem("Categories.SelfParent", "A category cannot be its own parent");

    public static readonly Error ParentCycle =
        Error.Problem("Categories.ParentCycle", "Selected category parent creates a cycle");

    public static readonly Error SlugAlreadyExists =
        Error.Conflict("Categories.SlugAlreadyExists", "Category slug already exists");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Categories.ConcurrencyConflict", "Category changed since it was loaded");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Categories.InvalidRowVersion", "Invalid row version");

    public static readonly Error ParentNotFound =
        Error.NotFound("Categories.ParentNotFound", "Parent category was not found");

    public static readonly Error WouldOrphanActiveProduct =
        Error.Problem("Categories.WouldOrphanActiveProduct", "Category archive would orphan an active product");

    public static readonly Error IdRequired =
        Error.Problem("Categories.IdRequired", "Category id is required");

    public static readonly Error EmptySelection =
        Error.Problem("Categories.EmptySelection", "Select at least one category");

    public static readonly Error SlugRequired =
        Error.Problem("Categories.SlugRequired", "Category slug is required");
}
