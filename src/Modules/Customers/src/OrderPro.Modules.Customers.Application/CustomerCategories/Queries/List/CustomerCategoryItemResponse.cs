namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.List;

public sealed record CustomerCategoryItemResponse(
    Guid Id,
    string Name,
    string Slug,
    string Color,
    int SortOrder,
    bool IsActive,
    string RowVersion = "");