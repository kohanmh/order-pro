namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;

public sealed record AccessibleStoreResponse(
    Guid Id,
    string Name,
    string Code);
