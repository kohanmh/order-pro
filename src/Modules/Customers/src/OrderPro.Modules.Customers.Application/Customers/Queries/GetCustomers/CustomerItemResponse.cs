namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;

public sealed record CustomerItemResponse(
    Guid Id,
    string Name,
    string FirstName,
    string LastName,
    string NationalCode,
    string EconomicCode,
    decimal CreditLimit,
    decimal CurrentCredit,
    bool IsActive);
