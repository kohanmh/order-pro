using System.Net.Http.Json;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Pricing.Infrastructure.Http;

internal sealed class CatalogClient : ICatalogClient
{
    private readonly HttpClient _httpClient;

    public CatalogClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default)
    {
        if (productIds.Count == 0)
        {
            return [];
        }
        HttpResponseMessage response = await _httpClient.PostAsJsonAsync(
            "v1/catalog/products/lookup",
            new { ids = productIds.Distinct().ToArray() },
            cancellationToken);

        response.EnsureSuccessStatusCode();

        IReadOnlyList<ProductLookupDto> products =
            await response.Content.ReadFromJsonAsync<IReadOnlyList<ProductLookupDto>>(cancellationToken);

        return products ?? [];
    }
}