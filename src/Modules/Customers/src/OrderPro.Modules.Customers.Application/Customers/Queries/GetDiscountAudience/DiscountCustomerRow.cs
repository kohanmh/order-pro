namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

internal sealed record DiscountCustomerRow(
    Guid Id,
    string Name,
    bool IsActive,
    bool IsDeleted,
    string Phone,
    string Address,
    string PostalCode,
    string NationalCode,
    string EconomicCode);
