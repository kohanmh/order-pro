using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;

namespace OrderPro.Modules.SalesAi.Infrastructure.Http;

internal sealed class CatalogProductClient(HttpClient httpClient) : ICatalogProductClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record CatalogProductCardDto(Guid Id);

    public async Task<IReadOnlySet<Guid>> FindExistingProductIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || httpClient.BaseAddress is null)
        {
            return new HashSet<Guid>();
        }

        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                "v1/catalog/products/by-ids",
                new { productIds = ids },
                Json,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new HashSet<Guid>();
            }

            IReadOnlyList<CatalogProductCardDto>? cards =
                await response.Content.ReadFromJsonAsync<IReadOnlyList<CatalogProductCardDto>>(Json, cancellationToken);
            return cards?.Select(item => item.Id).ToHashSet() ?? new HashSet<Guid>();
        }
        catch (HttpRequestException)
        {
            return new HashSet<Guid>();
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new HashSet<Guid>();
        }
    }
}
