namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetAll;

public sealed record StoreCategorySearchResponse(
    IReadOnlyList<StoreCategoryLookupResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record StoreCategoryLookupResponse(
    Guid Id,
    string Name);
