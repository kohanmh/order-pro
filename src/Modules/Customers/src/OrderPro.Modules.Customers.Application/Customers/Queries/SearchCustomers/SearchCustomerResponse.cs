namespace OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;

public sealed record SearchCustomersResponse(
    IReadOnlyList<SearchCustomerResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchCustomerResponse(
    Guid Id,
    string Name);
