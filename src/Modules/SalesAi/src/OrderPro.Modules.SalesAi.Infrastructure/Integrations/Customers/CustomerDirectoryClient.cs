using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;

namespace OrderPro.Modules.SalesAi.Infrastructure.Http;

internal sealed class CustomerDirectoryClient(ICustomerDirectoryApi directory, ICustomerStoreAccessApi access) : ICustomerDirectoryClient
{
    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default) =>
        directory.GetScopedCustomerNamesAsync(customerIds, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken = default) =>
        directory.GetScopedStoreNamesAsync(storeIds, cancellationToken);

    public Task<bool> CanAccessStoreAsync(Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
        access.CanCurrentUserAccessStoreAsync(customerId, storeId, cancellationToken);
}
