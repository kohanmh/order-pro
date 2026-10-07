using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Inventory.Infrastructure.Http;

internal sealed class CatalogClient(HttpClient httpClient) : ICatalogClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        if (productIds.Count == 0 || httpClient.BaseAddress is null)
        {
            return [];
        }

        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                "v1/catalog/products/lookup",
                new { ids = productIds.Distinct().ToArray() },
                Json,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            IReadOnlyList<ProductLookupDto>? products =
                await response.Content.ReadFromJsonAsync<IReadOnlyList<ProductLookupDto>>(Json, cancellationToken);

            return products ?? [];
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

    public async Task<IReadOnlyList<Guid>> SearchProductIdsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default)
    {
        string term = searchTerm.Trim();
        if (term.Length == 0 || httpClient.BaseAddress is null)
        {
            return [];
        }

        try
        {
            using HttpResponseMessage response = await httpClient.GetAsync(
                $"v1/catalog/admin/products/ids?searchTerm={Uri.EscapeDataString(term)}",
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            IReadOnlyList<Guid>? ids =
                await response.Content.ReadFromJsonAsync<IReadOnlyList<Guid>>(Json, cancellationToken);

            return ids ?? [];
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
