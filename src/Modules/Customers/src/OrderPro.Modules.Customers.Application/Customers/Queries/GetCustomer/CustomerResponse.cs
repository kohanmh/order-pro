namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;

public sealed record CustomerResponse(
    Guid Id,
    string Name);