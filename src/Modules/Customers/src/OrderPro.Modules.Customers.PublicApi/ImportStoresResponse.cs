namespace OrderPro.Modules.Customers.PublicApi;

public sealed record ImportStoresResponse(IReadOnlyList<ImportCustomersStoreItemResult> Results);

public sealed record ImportCustomersStoreItemResult(
    Guid Id,
    bool Succeeded,
    string? ErrorCode = null);
