using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Pricing.Infrastructure.Http;

internal sealed class CatalogClient(HttpClient httpClient) : ICatalogClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || httpClient.BaseAddress is null)
        {
            return [];
        }

        using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
            "v1/catalog/products/lookup",
            new { ids },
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
}
