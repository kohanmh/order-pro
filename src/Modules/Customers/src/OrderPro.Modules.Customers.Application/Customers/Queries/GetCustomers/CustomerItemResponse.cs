namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;

public sealed record CustomerItemResponse(
    Guid Id,
    string Code,
    string Name
    //string FirstName,
    //string LastName,
    //string NationalCode,
    //string EconomicCode,
    //string RegistrationNumber,
    //string Phone,
    //string Address,
    //string PostalCode,
    //string OutSourceID,
    //string OutSourceStatusID,
    //int? OutSourceCompanyID,
    //decimal CreditLimit,
    //decimal CurrentCredit,
    //decimal RemainingCredit,
    //IReadOnlyList<Guid> CategoryIds,
    //int StoreCount,
    //bool IsActive,
    //DateTime CreatedAt,
    //string RowVersion
    );
