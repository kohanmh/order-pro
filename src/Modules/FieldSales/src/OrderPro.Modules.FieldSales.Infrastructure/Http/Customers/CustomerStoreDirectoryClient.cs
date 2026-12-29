using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;

namespace OrderPro.Modules.FieldSales.Infrastructure.Http.Customers;

internal sealed class CustomerStoreDirectoryClient(ICustomerDirectoryApi directory) : ICustomerStoreDirectory
{
    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(IReadOnlyList<Guid> customerIds, string accessToken, CancellationToken cancellationToken = default) =>
        string.IsNullOrWhiteSpace(accessToken) ? Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>()) : directory.GetScopedCustomerNamesAsync(customerIds, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(IReadOnlyList<Guid> storeIds, string accessToken, CancellationToken cancellationToken = default) =>
        string.IsNullOrWhiteSpace(accessToken) ? Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>()) : directory.GetScopedStoreNamesAsync(storeIds, cancellationToken);
}
