namespace OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;

public sealed record SearchStoresResponse(
    IReadOnlyList<SearchStoreResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchStoreResponse(
    Guid Id,
    string Name);
