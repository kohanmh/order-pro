namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategories;

public sealed record CategoryAdminResponse(
    Guid Id,
    string Name,
    string Slug,
    Guid? ParentId,
    string ImagePath,
    bool IsActive,
    string RowVersion,
    IReadOnlyList<CategoryAdminResponse>? Children = null);
