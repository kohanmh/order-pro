using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;

public sealed record ImportCustomersCommand(IReadOnlyList<ImportCustomerItem> Items)
    : ICommand<ImportCustomersResult>;

public sealed record ImportCustomerItem(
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

public sealed record ImportCustomersResult(IReadOnlyList<ImportCustomerItemResult> Results);

public sealed record ImportCustomerItemResult(Guid Id, bool Succeeded, string? ErrorCode = null);

public static class ImportCustomerActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
