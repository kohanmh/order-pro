namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;

public sealed record CustomerResponse(
    Guid Id,
    string Code,
    string Name,
    string FirstName,
    string LastName,
    string NationalCode,
    string EconomicCode,
    string RegistrationNumber,
    string Phone,
    string Address,
    string PostalCode,
    string OutSourceID,
    string OutSourceStatusID,
    int? OutSourceCompanyID,
    decimal CreditLimit,
    decimal CurrentCredit,
    decimal RemainingCredit,
    bool IsActive,
    DateTime CreatedAt,
    string RowVersion);
