namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategories;

public sealed record CategoryItemResponse(
    Guid Id,
    string Name,
    string Slug,
    Guid? ParentId,
    string ImagePath,
    bool IsActive,
    string RowVersion);
