using System.Net.Http.Json;
using OrderPro.Modules.Customers.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Customers.Infrastructure.Http;

internal sealed class PricingClient : IPricingClient
{
    private readonly HttpClient _httpClient;

    public PricingClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<IReadOnlyList<VendorResponse>> GetVendorsAsync(IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken = default)
    {
        HttpResponseMessage response = await _httpClient.PostAsJsonAsync(
            "v1/pricing/admin/vendors/lookup",
            new { ids = vendorIds },
            cancellationToken);

        IReadOnlyList<VendorResponse> vendors = await response.Content.ReadFromJsonAsync<IReadOnlyList<VendorResponse>>(cancellationToken);

        return vendors;
    }
}