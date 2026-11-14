namespace OrderPro.Modules.Customers.PublicApi;

public sealed record ImportCustomersRequest(IReadOnlyList<ImportCustomersCustomerItem> Items);

public sealed record ImportCustomersCustomerItem(
    Guid Id,
    int Action,
    string IdempotencyKey,
    string Code,
    string Name,
    string FirstName = "",
    string LastName = "",
    string NationalCode = "",
    string EconomicCode = "",
    string RegistrationNumber = "",
    string Phone = "",
    string Address = "",
    string PostalCode = "",
    decimal CreditLimit = 0,
    bool IsActive = true,
    bool IsDeleted = false,
    Guid? DeletedByUserId = null,
    string? DeleteReason = null,
    string OutSourceID = "",
    string OutSourceStatusID = "",
    int? OutSourceCompanyID = null);

public static class CustomerImportActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
