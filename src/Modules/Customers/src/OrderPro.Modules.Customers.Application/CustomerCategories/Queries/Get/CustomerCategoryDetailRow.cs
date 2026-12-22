namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.Get;

internal sealed record CustomerCategoryDetailRow(
    Guid Id,
    string Name,
    string Slug,
    string Description,
    string Color,
    int SortOrder,
    bool IsActive,
    byte[] RowVersion);
