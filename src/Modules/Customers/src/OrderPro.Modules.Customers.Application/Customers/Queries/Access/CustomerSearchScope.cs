namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal sealed record CustomerSearchScope(
    Guid UserId,
    bool CanReadDirectory,
    Guid? DelegatedCustomerId = null,
    Guid? DelegatedStoreId = null);
