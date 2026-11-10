namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.Get;

public sealed record CustomerCategoryDetailResponse(
    Guid Id,
    string Name,
    string Slug,
    string Description,
    string Color,
    int SortOrder,
    bool IsActive,
    string RowVersion);
