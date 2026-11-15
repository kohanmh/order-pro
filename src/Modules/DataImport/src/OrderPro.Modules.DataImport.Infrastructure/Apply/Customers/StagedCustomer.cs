namespace OrderPro.Modules.DataImport.Infrastructure.Apply.Customers;

internal sealed partial class CustomersImportApplicator
{
    private sealed record StagedCustomer(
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
        decimal CreditLimit,
        decimal CurrentCredit,
        bool IsActive,
        DateTime? DeletedAt,
        bool IsDeleted,
        Guid? DeletedByUserId,
        string? DeleteReason,
        string OutSourceID,
        string OutSourceStatusID,
        int? OutSourceCompanyID,
        int DMLTypeID);
}
