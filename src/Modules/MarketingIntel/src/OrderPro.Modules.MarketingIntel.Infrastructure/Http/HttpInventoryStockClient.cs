using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal sealed class HttpInventoryStockClient(HttpClient http, IHttpContextAccessor httpContextAccessor)
    : IInventoryStockClient
{
    public async Task<InventoryStockCheck> CheckAsync(Guid? productId, CancellationToken cancellationToken)
    {
        if (productId is null || productId == Guid.Empty)
        {
            return new InventoryStockCheck(InventoryStockStatus.ConditionOff, "stock_condition_off");
        }

        if (http.BaseAddress is null)
        {
            return new InventoryStockCheck(InventoryStockStatus.Unknown, "stock_configuration_incomplete");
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
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return new InventoryStockCheck(InventoryStockStatus.Unauthorized, "stock_unauthorized");
            }

            if (!response.IsSuccessStatusCode)
            {
                return new InventoryStockCheck(InventoryStockStatus.Unknown, "stock_lookup_failed");
            }

            await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using JsonDocument document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("available", out JsonElement availableElement)
                || availableElement.ValueKind != JsonValueKind.Number
                || !availableElement.TryGetDecimal(out decimal available))
            {
                return new InventoryStockCheck(InventoryStockStatus.Unknown, "stock_response_invalid");
            }

            return available > 0
                ? new InventoryStockCheck(InventoryStockStatus.Confirmed, "stock_confirmed")
                : new InventoryStockCheck(InventoryStockStatus.Insufficient, "out_of_stock");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            return new InventoryStockCheck(InventoryStockStatus.Unknown, "stock_lookup_failed");
        }
        catch (TaskCanceledException)
        {
            return new InventoryStockCheck(InventoryStockStatus.Unknown, "stock_timeout");
        }
        catch (JsonException)
        {
            return new InventoryStockCheck(InventoryStockStatus.Unknown, "stock_response_invalid");
        }
    }
}