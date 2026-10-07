using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Inventory.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Inventory.Infrastructure.Http;

internal sealed class VendorBranchLookupClient(HttpClient httpClient) : IVendorBranchLookupClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<VendorBranchLookupItem> items = await GetAsync(vendorBranchIds, cancellationToken);
        return items
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);
    }

    public async Task<IReadOnlyList<VendorBranchLookupItem>> GetAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = vendorBranchIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0 || httpClient.BaseAddress is null)
        {
            return [];
        }

        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                "v1/pricing/admin/vendor-branches/lookup",
                new { ids },
                Json,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            VendorBranchLookupItem[] items =
                await response.Content.ReadFromJsonAsync<VendorBranchLookupItem[]>(Json, cancellationToken) ?? [];

            return items;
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
