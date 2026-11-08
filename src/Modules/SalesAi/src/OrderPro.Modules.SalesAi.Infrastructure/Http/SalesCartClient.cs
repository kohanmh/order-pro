using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.SalesAi.Application.Abstractions.Ordering;

namespace OrderPro.Modules.SalesAi.Infrastructure.Http;

internal sealed class SalesCartClient(HttpClient httpClient) : ISalesCartClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<bool> AddProductsAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<SalesCartLine> lines,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty || storeId == Guid.Empty || lines.Count == 0 || httpClient.BaseAddress is null)
        {
            return false;
        }

        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                "v1/ordering/carts/add-products",
                new
                {
                    customerId,
                    storeId,
                    lines = lines.Select(item => new { productId = item.ProductId, quantity = item.Quantity }).ToArray(),
                    idempotencyKey
                },
                Json,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            // add-products returns 200 even when every line is skipped (offer_unavailable).
            AddProductsBody? body =
                await response.Content.ReadFromJsonAsync<AddProductsBody>(Json, cancellationToken);
            return body?.Added is { Count: > 0 };
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    private sealed record AddProductsBody(IReadOnlyList<JsonElement>? Added);
}
