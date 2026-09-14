namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;

public sealed record StoreItemResponse(
    Guid Id,
    Guid CustomerId,
    string CustomerName,
    string Name,
    string Code,
    string Phone,
    bool IsActive);
