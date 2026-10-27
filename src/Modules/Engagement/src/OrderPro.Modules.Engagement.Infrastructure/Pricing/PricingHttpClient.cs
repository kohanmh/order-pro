using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Engagement.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Engagement.Infrastructure.Pricing;

internal sealed class PricingHttpClient(HttpClient httpClient) : IPricingClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<VendorLookupDto>> GetVendorsAsync(
        IReadOnlyCollection<Guid> vendorIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. vendorIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || httpClient.BaseAddress is null)
        {
            return [];
        }

        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                "v1/pricing/admin/vendors/lookup",
                new { ids },
                Json,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            LookupRow[] rows =
                await response.Content.ReadFromJsonAsync<LookupRow[]>(Json, cancellationToken) ?? [];

            return
            [
                .. rows
                    .Where(row => row.VendorId != Guid.Empty)
                    .GroupBy(row => row.VendorId)
                    .Select(group => new VendorLookupDto(
                        group.Key,
                        group.First().VendorName ?? string.Empty))
            ];
        }
        catch (HttpRequestException)
        {
            return [];
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private sealed record LookupRow(Guid VendorId, string? VendorName);
}
