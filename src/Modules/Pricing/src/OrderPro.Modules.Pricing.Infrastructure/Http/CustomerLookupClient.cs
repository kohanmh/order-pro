using OrderPro.Modules.Pricing.Application.Abstractions.Customers;

namespace OrderPro.Modules.Pricing.Infrastructure.Http;

internal sealed class CustomerLookupClient(HttpClient httpClient) : ICustomerLookupClient
{
    public Task<IReadOnlyList<NamedLookupDto>> GetCustomersAsync(
        IReadOnlyCollection<Guid> customerIds,
        CancellationToken cancellationToken = default) =>
        NamedLookupHttp.PostByIdsAsync(httpClient, "v1/customers/by-ids", customerIds, cancellationToken);
}
