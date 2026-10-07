using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Ordering.Infrastructure.Http;

internal sealed class CatalogProductLookupClient(HttpClient http) : ICatalogProductLookupClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyDictionary<Guid, CatalogProductLookupItem>> GetByIdsAsync(
        IReadOnlyList<Guid> productIds,
        string accessToken,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || string.IsNullOrWhiteSpace(accessToken) || http.BaseAddress is null)
        {
            return new Dictionary<Guid, CatalogProductLookupItem>();
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/catalog/products/lookup")
        {
            Content = JsonContent.Create(new { ids }, options: Json)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new Dictionary<Guid, CatalogProductLookupItem>();
            }

            CatalogProductLookupItem[] items =
                await response.Content.ReadFromJsonAsync<CatalogProductLookupItem[]>(Json, cancellationToken) ?? [];
            return items
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());
        }
        catch (HttpRequestException)
        {
            return new Dictionary<Guid, CatalogProductLookupItem>();
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new Dictionary<Guid, CatalogProductLookupItem>();
        }
    }
}
