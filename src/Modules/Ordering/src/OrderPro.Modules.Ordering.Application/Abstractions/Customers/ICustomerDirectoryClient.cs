

namespace OrderPro.Modules.Ordering.Application.Abstractions.Customers;

public sealed record NamedDirectoryItem(Guid Id, string Name);

public interface ICustomerDirectoryClient
{
    Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        string accessToken,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(
        IReadOnlyList<Guid> storeIds,
        string accessToken,
        CancellationToken cancellationToken);
}
