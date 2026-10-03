using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Infrastructure.Http;

internal sealed class VendorBranchLookupClient(HttpClient http) : IVendorBranchLookupClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyDictionary<Guid, VendorBranchLookupItem>> GetByIdsAsync(
        IReadOnlyList<Guid> vendorBranchIds,
        string accessToken,
        CancellationToken cancellationToken)
    {
        if (vendorBranchIds.Count == 0 || string.IsNullOrWhiteSpace(accessToken) || http.BaseAddress is null)
        {
            return new Dictionary<Guid, VendorBranchLookupItem>();
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/pricing/admin/vendor-branches/lookup")
        {
            Content = JsonContent.Create(new { ids = vendorBranchIds.Distinct() }, options: Json)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new Dictionary<Guid, VendorBranchLookupItem>();
            }

            VendorBranchLookupItem[] items =
                await response.Content.ReadFromJsonAsync<VendorBranchLookupItem[]>(Json, cancellationToken) ?? [];
            return items
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());
        }
        catch (HttpRequestException)
        {
            return new Dictionary<Guid, VendorBranchLookupItem>();
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new Dictionary<Guid, VendorBranchLookupItem>();
        }
    }
}
