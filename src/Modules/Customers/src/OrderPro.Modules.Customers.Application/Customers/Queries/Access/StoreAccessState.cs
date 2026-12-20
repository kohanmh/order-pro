namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal sealed record StoreAccessState(
    Guid Id, Guid CustomerId, string Name, string Code, bool IsActive, bool IsAssigned);
