namespace OrderPro.Modules.Customers.PublicApi;

public sealed record CustomerDiscountCategories(
    IReadOnlyList<Guid> CustomerCategoryIds, IReadOnlyList<Guid> StoreCategoryIds);
