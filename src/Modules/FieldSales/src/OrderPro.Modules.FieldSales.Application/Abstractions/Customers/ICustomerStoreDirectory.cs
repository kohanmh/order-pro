namespace OrderPro.Modules.FieldSales.Application.Abstractions.Customers;

public interface ICustomerStoreDirectory
{
    Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        string accessToken,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(
        IReadOnlyList<Guid> storeIds,
        string accessToken,
        CancellationToken cancellationToken = default);
}
