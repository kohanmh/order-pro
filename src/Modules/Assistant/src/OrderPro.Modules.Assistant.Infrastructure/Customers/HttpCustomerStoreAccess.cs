using System.Net.Http.Headers;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Customers;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Customers;

internal sealed class HttpCustomerStoreAccess(HttpClient httpClient) : ICustomerStoreAccess
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result> EnsureAccessibleAsync(
        Guid customerId,
        Guid storeId,
        string bearer,
        CancellationToken cancellationToken)
    {
        if (customerId == Guid.Empty || storeId == Guid.Empty || string.IsNullOrWhiteSpace(bearer))
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"v1/me/customers/{customerId:D}/stores");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure(AssistantErrors.Invalid);
            }

            string payload = await response.Content.ReadAsStringAsync(cancellationToken);
            StoreRow[] stores = ReadStores(payload);
            return stores.Any(item => item.Id == storeId)
                ? Result.Success()
                : Result.Failure(AssistantErrors.Invalid);
        }
        catch (HttpRequestException)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }
        catch (JsonException)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }
    }

    private static StoreRow[] ReadStores(string payload)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(payload) ? "[]" : payload);
        JsonElement root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Object)
        {
            if (root.TryGetProperty("items", out JsonElement items))
            {
                root = items;
            }
            else if (root.TryGetProperty("data", out JsonElement data))
            {
                root = data.ValueKind == JsonValueKind.Object && data.TryGetProperty("items", out JsonElement nested)
                    ? nested
                    : data;
            }
        }

        return JsonSerializer.Deserialize<StoreRow[]>(root.GetRawText(), Json) ?? [];
    }

    private sealed record StoreRow(Guid Id);
}
