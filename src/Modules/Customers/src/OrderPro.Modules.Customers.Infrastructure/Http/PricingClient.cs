using System.Net.Http.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Identity.Infrastructure.Http;

internal sealed class PricingClient : IPricingClient
{
    private readonly HttpClient _httpClient;

    public PricingClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<IReadOnlyList<VendorResponse>> GetVendorsAsync(IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken = default)
    {
        HttpResponseMessage response = await _httpClient.GetAsync(
            $"api/v1/organizations",
            cancellationToken);



        IReadOnlyList<VendorResponse> vendors = await response.Content.ReadFromJsonAsync<IReadOnlyList<VendorResponse>>(cancellationToken);

        return vendors;
    }
}