using System.Net.Http.Json;
using OrderPro.Modules.Pricing.Application.Abstractions.Customers;

namespace OrderPro.Modules.Pricing.Infrastructure.Http;

internal static class NamedLookupHttp
{
    public static async Task<IReadOnlyList<NamedLookupDto>> PostByIdsAsync(
        HttpClient httpClient,
        string relativeUrl,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken)
    {
        Guid[] distinct = [.. ids.Where(id => id != Guid.Empty).Distinct()];
        if (distinct.Length == 0)
        {
            return [];
        }

        HttpResponseMessage response = await httpClient.PostAsJsonAsync(
            relativeUrl,
            new { ids = distinct },
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return [];
        }

        IReadOnlyList<NamedLookupDto>? items =
            await response.Content.ReadFromJsonAsync<IReadOnlyList<NamedLookupDto>>(cancellationToken);

        return items ?? [];
    }
}
