namespace OrderPro.Modules.Customers.PublicApi;

public sealed record ImportCustomersResponse(
    IReadOnlyList<ImportCustomersCustomerItemResult> Results);

public sealed record ImportCustomersCustomerItemResult(
    Guid Id,
    bool Succeeded,
    string? ErrorCode = null);
