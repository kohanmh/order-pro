namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAllCategories;

public sealed record AllCategoryResponse(
    Guid Id,
    string Name,
    Guid? ParentId,
    string? ImagePath);
