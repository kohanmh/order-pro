namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.List;

public sealed record StoreCategoryItemResponse(
    Guid Id,
    string Name,
    decimal DiscountPercent,
    int StoreCounts,
    bool IsDefault);