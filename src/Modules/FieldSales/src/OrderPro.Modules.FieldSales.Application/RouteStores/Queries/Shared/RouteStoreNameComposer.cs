using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Shared;

internal static class RouteStoreNameComposer
{
    internal static async Task<(
        IReadOnlyDictionary<Guid, string> Stores,
        IReadOnlyDictionary<Guid, string> Customers)> LoadAsync(
        ICustomerStoreDirectory directory,
        IReadOnlyList<Guid> storeIds,
        IReadOnlyList<Guid> customerIds,
        string accessToken,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, string> stores = await directory.GetStoreNamesAsync(
            storeIds,
            accessToken,
            cancellationToken);
        IReadOnlyDictionary<Guid, string> customers = await directory.GetCustomerNamesAsync(
            customerIds,
            accessToken,
            cancellationToken);
        return (stores, customers);
    }

    internal static RouteStoreNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);
}
