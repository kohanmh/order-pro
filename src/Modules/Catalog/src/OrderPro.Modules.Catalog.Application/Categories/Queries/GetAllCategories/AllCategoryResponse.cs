namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAllCategories;

public sealed record AllCategoryResponse(
    Guid Id,
    string Name,
    string Slug,
    Guid? ParentId,
    string? ImagePath);
