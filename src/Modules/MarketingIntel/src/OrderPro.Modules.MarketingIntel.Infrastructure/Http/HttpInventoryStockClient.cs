using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal sealed class HttpInventoryStockClient(HttpClient http, IHttpContextAccessor httpContextAccessor)
    : IInventoryStockClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<bool> IsInStockAsync(Guid? productId, CancellationToken cancellationToken)
    {
        if (productId is null || productId == Guid.Empty)
        {
            return true;
        }

        if (http.BaseAddress is null)
        {
            return true;
        }

        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"v1/inventory/assistant/products/{productId:D}/availability");
            string? bearer = httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
            if (!string.IsNullOrWhiteSpace(bearer))
            {
                if (bearer.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                {
                    request.Headers.Authorization = AuthenticationHeaderValue.Parse(bearer);
                }
                else
                {
                    request.Headers.TryAddWithoutValidation("Authorization", bearer);
                }
            }

            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return true;
            }

            StockBody? body = await response.Content.ReadFromJsonAsync<StockBody>(Json, cancellationToken);
            return body is null || body.Available > 0 || body.Quantity > 0;
        }
        catch (HttpRequestException)
        {
            return true;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return true;
        }
    }

    private sealed record StockBody(decimal Available, decimal Quantity);
}
