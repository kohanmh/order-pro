using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;

namespace OrderPro.Modules.Customers.Infrastructure.Integrations.Pricing;

internal sealed class PricingClient : IPricingClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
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

    public async Task<IReadOnlyList<VendorBranchLookup>> GetVendorBranchesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. vendorBranchIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || _httpClient.BaseAddress is null)
        {
            return [];
        }

        try
        {
            using HttpResponseMessage response = await _httpClient.PostAsJsonAsync(
                "v1/pricing/admin/vendor-branches/lookup",
                new { ids },
                Json,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            return await response.Content.ReadFromJsonAsync<VendorBranchLookup[]>(Json, cancellationToken)
                ?? [];
        }
        catch (HttpRequestException)
        {
            return [];
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return [];
        }
    }

    public async Task<IReadOnlyList<ActiveVendorCatalogItem>> ListActiveVendorsAsync(
        CancellationToken cancellationToken = default)
    {
        if (_httpClient.BaseAddress is null)
        {
            return [];
        }

        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(
                "v1/pricing/vendors/active",
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            return await response.Content.ReadFromJsonAsync<ActiveVendorCatalogItem[]>(Json, cancellationToken)
                ?? [];
        }
        catch (HttpRequestException)
        {
            return [];
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return [];
        }
    }
}