namespace OrderPro.Modules.SalesAi.Application.Abstractions.Customers;

public interface ICustomerDirectoryClient
{
    Task<bool> CanAccessStoreAsync(
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(
        IReadOnlyList<Guid> storeIds,
        CancellationToken cancellationToken = default);
}
