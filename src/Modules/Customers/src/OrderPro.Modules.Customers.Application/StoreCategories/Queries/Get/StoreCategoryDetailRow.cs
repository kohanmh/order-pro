namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.Get;

internal sealed record StoreCategoryDetailRow(
    Guid Id,
    string Name,
    decimal DiscountPercent,
    bool IsDefault,
    int SortOrder);
