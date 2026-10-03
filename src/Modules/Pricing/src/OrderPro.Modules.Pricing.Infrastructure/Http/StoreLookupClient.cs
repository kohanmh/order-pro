using OrderPro.Modules.Pricing.Application.Abstractions.Customers;

namespace OrderPro.Modules.Pricing.Infrastructure.Http;

internal sealed class StoreLookupClient(HttpClient httpClient) : IStoreLookupClient
{
    public Task<IReadOnlyList<NamedLookupDto>> GetStoresAsync(
        IReadOnlyCollection<Guid> storeIds,
        CancellationToken cancellationToken = default) =>
        NamedLookupHttp.PostByIdsAsync(httpClient, "v1/stores/by-ids", storeIds, cancellationToken);
}
